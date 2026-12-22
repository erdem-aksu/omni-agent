using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using Shouldly;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationDelegateServiceTests
{
    private readonly IAgentMessagingPlugin _messaging = Substitute.For<IAgentMessagingPlugin, IAgentKernelPlugin>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly AutomationDelegateService _service;

    public AutomationDelegateServiceTests()
    {
        _clock.Now.Returns(_ => DateTime.UtcNow);
        _service = new AutomationDelegateService(new AutomationStepPromptBuilder(), new TestStringLocalizer<OmniAgentResource>(), _clock);
    }

    [Fact]
    public async Task Delegate_step_should_return_the_target_result_and_the_target_run_ids()
    {
        var targetAgentId = Guid.NewGuid();
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        _messaging
            .DelegateAutomationStepAsync(targetAgentId, Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new AutomationDelegationResult { Success = true, Result = "the target output", Runs = [run] });

        var result = await _service.ExecuteStepAsync(CreateStep(targetAgentId), CreateContext(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.Result.ShouldBe("the target output");
        result.ChildRunIds.ShouldBe([run.RunId]);
    }

    [Fact]
    public async Task Delegate_step_should_fail_with_the_target_error_and_the_target_run_ids()
    {
        var targetAgentId = Guid.NewGuid();
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        _messaging
            .DelegateAutomationStepAsync(targetAgentId, Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(
                new AutomationDelegationResult
                {
                    ErrorMessage = "the target failed",
                    TargetAgentId = targetAgentId,
                    TargetAgentName = "Target",
                    Runs = [run]
                }
            );

        var result = await _service.ExecuteStepAsync(CreateStep(targetAgentId), CreateContext(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("the target failed");
        result.ErrorMessage.ShouldContain(run.RunId.ToString());
    }

    [Fact]
    public async Task Delegate_step_should_report_a_timeout_with_the_target_run_ids()
    {
        var targetAgentId = Guid.NewGuid();
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        _messaging
            .DelegateAutomationStepAsync(targetAgentId, Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(
                new AutomationDelegationResult
                {
                    TimedOut = true,
                    TargetAgentId = targetAgentId,
                    TargetAgentName = "Target",
                    Runs = [run]
                }
            );

        var result = await _service.ExecuteStepAsync(CreateStep(targetAgentId), CreateContext(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain(run.RunId.ToString());
        result.ChildRunIds.ShouldBe([run.RunId]);
    }

    [Fact]
    public async Task Delegate_step_should_pass_the_parent_depth_plus_one()
    {
        var targetAgentId = Guid.NewGuid();
        var capturedDepth = 0;
        _messaging
            .DelegateAutomationStepAsync(targetAgentId, Arg.Any<string>(), Arg.Do<int>(x => capturedDepth = x), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new AutomationDelegationResult { Success = true, Result = "done" });

        var context = CreateContext(new Dictionary<string, string?> { ["Depth"] = "3" });

        await _service.ExecuteStepAsync(CreateStep(targetAgentId), context, CancellationToken.None);

        capturedDepth.ShouldBe(4);
    }

    [Fact]
    public async Task Delegate_step_should_time_out_before_its_own_step_timeout()
    {
        var step = CreateStep(Guid.NewGuid());
        step.TimeoutSeconds = 30;
        _messaging
            .DelegateAutomationStepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new AutomationDelegationResult { Success = true, Result = "done" });

        await _service.ExecuteStepAsync(step, CreateContext(), CancellationToken.None);

        await _messaging
            .Received(1)
            .DelegateAutomationStepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), 25, Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delegate_step_should_stop_a_delegation_loop_at_the_max_depth()
    {
        var context = CreateContext(new Dictionary<string, string?> { ["Depth"] = AgentDelegationLimits.MaxDepth.ToString() });

        var result = await _service.ExecuteStepAsync(CreateStep(Guid.NewGuid()), context, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("AgentTaskMaxDepthExceeded");
        await _messaging
            .DidNotReceive()
            .DelegateAutomationStepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delegate_step_should_mark_a_side_effect()
    {
        var targetAgentId = Guid.NewGuid();
        _messaging
            .DelegateAutomationStepAsync(targetAgentId, Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new AutomationDelegationResult { Success = true, Result = "done" });

        using var scope = AgentRunContext.Begin(Guid.NewGuid());

        await _service.ExecuteStepAsync(CreateStep(targetAgentId), CreateContext(), CancellationToken.None);

        scope.SideEffectOccurred.ShouldBeTrue();
    }

    [Fact]
    public async Task Delegate_step_should_fail_without_a_target_agent()
    {
        var result = await _service.ExecuteStepAsync(
            new AutomationStepDto { Order = 1, Name = "Delegate", Description = "Do it", ExecutionType = AutomationStepExecutionType.DelegateToAgent },
            CreateContext(),
            CancellationToken.None
        );

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("DelegateTargetRequired");
    }

    [Fact]
    public async Task Delegate_step_should_fail_without_the_messaging_plugin()
    {
        var result = await _service.ExecuteStepAsync(
            CreateStep(Guid.NewGuid()),
            CreateContext(withMessagingPlugin: false),
            CancellationToken.None
        );

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("DelegateMessagingPluginRequired");
    }

    private AutomationStepDto CreateStep(Guid targetAgentId) =>
        new()
        {
            Order = 1,
            Name = "Delegate",
            Description = "Do the thing",
            ExecutionType = AutomationStepExecutionType.DelegateToAgent,
            Parameters =
            [
                new AutomationStepParameterDto
                {
                    Name = AutomationStepParameterNames.DelegateTargetAgentId,
                    Value = targetAgentId.ToString()
                }
            ]
        };

    private AutomationExecutionContext CreateContext(
        Dictionary<string, string?>? eventData = null,
        bool withMessagingPlugin = true)
    {
        var kernel = new Kernel();
        kernel.Data["Plugins"] = withMessagingPlugin
            ? new List<IAgentKernelPlugin> { (IAgentKernelPlugin) _messaging }
            : [];

        var context = new AutomationExecutionContext
        {
            Kernel = kernel,
            Automation = new AutomationDto
            {
                Id = Guid.NewGuid(),
                Name = "Parent",
                Description = "Parent automation",
                Timeout = TimeSpan.FromSeconds(120)
            },
            Agent = new AgentDto { Name = "Parent agent" },
            ExecutionStartTime = DateTime.UtcNow
        };

        if (eventData != null)
        {
            context.GlobalContext["EventData"] = eventData;
        }

        return context;
    }
}