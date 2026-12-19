using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Plugins.Providers;
using OmniAgent.Chats;
using OmniAgent.SemanticKernel;
using Shouldly;
using Volo.Abp.Security.Encryption;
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

        var result = await CreateExecutor()
            .ExecuteDirectToolAsync(step, CreateContext(kernel, Guid.NewGuid()), CancellationToken.None);

        result.Success.ShouldBeFalse();
    }

    [Theory]
    [InlineData("TelegramMessageReceived", ChatCallerSessionIds.ExternalChannel)]
    [InlineData("ChatMessageReceived", "session-1")]
    [InlineData(null, "")]
    public async Task Direct_step_should_report_external_channel_turns_to_the_hub(string? eventName, string expectedSessionId)
    {
        var kernel = new Kernel();
        var callerSessionIds = new List<string>();
        var function = KernelFunctionFactory.CreateFromMethod(
            () => callerSessionIds.Add(ChatExecutionContext.CallerSessionId),
            "Probe"
        );
        kernel.ImportPluginFromFunctions("Local", [function]);

        var context = CreateContext(kernel, Guid.NewGuid());

        if (eventName != null)
        {
            context.GlobalContext["EventName"] = eventName;
            context.GlobalContext["EventData"] = new Dictionary<string, string?> { ["SessionId"] = "session-1" };
        }

        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "Probe",
            Action = "Local-Probe",
            ExecutionType = AutomationStepExecutionType.Direct
        };

        var result = await CreateExecutor().ExecuteDirectToolAsync(step, context, CancellationToken.None);

        result.Success.ShouldBeTrue();
        callerSessionIds.ShouldBe([expectedSessionId]);
        ChatExecutionContext.Current.ShouldBeNull();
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

        return await CreateExecutor()
            .ExecuteDirectToolAsync(step, CreateContext(kernel, automationId ?? Guid.NewGuid()), CancellationToken.None);
    }

    private static AutomationStepExecutor CreateExecutor()
    {
        var services = new ServiceCollection().AddTransient<AgentTelegramPluginDefinitionProvider>();
        var options = new AgentPluginOptions();
        options.DefinitionProviders.Add<AgentTelegramPluginDefinitionProvider>();

        return new AutomationStepExecutor(
            new AutomationStepPromptBuilder(),
            [],
            new AgentPluginManager(
                Options.Create(options),
                services.BuildServiceProvider(),
                Substitute.For<IStringEncryptionService>()
            )
        );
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