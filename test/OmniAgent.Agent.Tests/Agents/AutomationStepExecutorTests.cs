using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationStepExecutorTests
{
    private readonly List<string> _calls = [];
    private readonly List<string> _logs = [];
    private readonly IAgentApprovalGate _gate = Substitute.For<IAgentApprovalGate>();

    [Fact]
    public async Task Direct_step_that_needs_approval_should_not_run_when_rejected()
    {
        _gate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromException(new ArgumentException("rejected")));

        var result = await ExecuteAsync(requiresApproval: true);

        result.Success.ShouldBeFalse();
        _calls.ShouldBeEmpty();
        await _gate.Received(1).EnsureApprovedAsync(
            Arg.Is<string>(x => x.Contains("Local.Wipe") && x.Contains("everything")),
            "Local",
            Arg.Any<int>()
        );
    }

    [Fact]
    public async Task Direct_step_that_needs_approval_should_run_once_approved()
    {
        _gate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns(Task.CompletedTask);

        var result = await ExecuteAsync(requiresApproval: true);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["everything"]);
    }

    [Fact]
    public async Task Direct_step_without_approval_requirement_should_run_without_asking_and_be_audited()
    {
        var automationId = Guid.NewGuid();

        var result = await ExecuteAsync(requiresApproval: false, automationId);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["everything"]);
        await _gate.DidNotReceive().EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>());
        _logs.ShouldHaveSingleItem().ShouldContain($"automation {automationId}");
    }

    [Fact]
    public async Task Direct_step_with_unknown_action_should_fail()
    {
        var kernel = new Kernel();
        var step = new AutomationStepDto { Order = 1, Name = "Step", Action = "Nope-Missing" };

        var result = await new AutomationStepExecutor(new AutomationStepPromptBuilder(), [])
            .ExecuteDirectToolAsync(step, CreateContext(kernel, Guid.NewGuid()), CancellationToken.None);

        result.Success.ShouldBeFalse();
    }

    private async Task<StepExecutionResult> ExecuteAsync(bool requiresApproval, Guid? automationId = null)
    {
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod((string target) => _calls.Add(target), "Wipe");
        var plugin = kernel.ImportPluginFromFunctions("Local", [function]);

        if (requiresApproval)
        {
            ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(plugin["Wipe"]));
        }

        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(_gate));
        kernel.FunctionInvocationFilters.Add(new ToolAuditFilter(CreateLogService(), Guid.NewGuid()));

        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "Wipe",
            Action = "Local-Wipe",
            ExecutionType = AutomationStepExecutionType.Direct,
            Parameters = [new AutomationStepParameterDto("target", "everything")]
        };

        return await new AutomationStepExecutor(new AutomationStepPromptBuilder(), [])
            .ExecuteDirectToolAsync(step, CreateContext(kernel, automationId ?? Guid.NewGuid()), CancellationToken.None);
    }

    private static AutomationExecutionContext CreateContext(Kernel kernel, Guid automationId) =>
        new()
        {
            Kernel = kernel,
            Automation = new AutomationDto { Id = automationId }
        };

    private IAgentLogAppService CreateLogService()
    {
        var service = Substitute.For<IAgentLogAppService>();
        service.CreateAgentLogForClientAsync(Arg.Do<AgentLogUpsertDto>(x => _logs.Add(x.Message))).Returns(Task.CompletedTask);

        return service;
    }
}