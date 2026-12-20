using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.SemanticKernel;
using OmniAgent.Workers;
using Shouldly;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

public class DispatchedStepExecutorTests
{
    private readonly List<string> _calls = [];
    private readonly List<AutomationRunDto> _reports = [];
    private readonly AgentRunCancellationRegistry _runCancellations = new();
    private readonly DispatchedStepExecutor _executor;

    public DispatchedStepExecutorTests()
    {
        var promptBuilder = new AutomationStepPromptBuilder();
        var runAppService = Substitute.For<IAutomationRunAppService>();
        runAppService
            .ReportRunForClientAsync(Arg.Any<AutomationRunDto>())
            .Returns(
                callInfo =>
                {
                    _reports.Add(callInfo.Arg<AutomationRunDto>());

                    return Task.FromResult(new AutomationRunReportResultDto());
                }
            );

        _executor = new DispatchedStepExecutor(
            new AutomationExecutionEngine(
                new AutomationStepConditionEvaluator(promptBuilder),
                new AutomationStepExecutor(
                    promptBuilder,
                    [],
                    new AgentPluginManager(
                        Options.Create(new AgentPluginOptions()),
                        new ServiceCollection().BuildServiceProvider(),
                        Substitute.For<IStringEncryptionService>()
                    )
                ),
                new AutomationEscalationService(Substitute.For<IAgentApprovalGate>(), promptBuilder),
                new AutomationHumanInputService(Substitute.For<IAgentApprovalGate>(), promptBuilder),
                new AutomationDelegateService(promptBuilder, new TestStringLocalizer<OmniAgentResource>(), Substitute.For<IClock>()),
                promptBuilder
            ),
            runAppService,
            _runCancellations,
            Substitute.For<IClock>()
        );
    }

    [Fact]
    public async Task Dispatch_should_run_the_step_on_the_target_kernel_and_report_the_run()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(Step(1, "Echo", ("text", "hello")));

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.Result.ShouldBe("hello");
        result.ToolsUsed.ShouldContain("Local-Echo");
        _calls.ShouldBe(["hello"]);

        _reports.Count.ShouldBe(2);
        _reports[0].Status.ShouldBe(AutomationRunStatus.Running);
        _reports[0].AutomationId.ShouldBe(dispatch.AutomationId);
        _reports[1].Status.ShouldBe(AutomationRunStatus.Completed);
        _reports[1].Steps.ShouldHaveSingleItem().Status.ShouldBe(AutomationStepStatus.Completed);
    }

    [Fact]
    public async Task Dispatch_should_seed_the_previous_step_results_for_templates()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(
            Step(2, "Echo", ("text", "{{Step1.Result}}")),
            new AutomationStepResumeData { Order = 1, Success = true, Result = "from the first agent" }
        );

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["from the first agent"]);
    }

    [Fact]
    public async Task Dispatch_should_link_the_parent_run_in_the_reported_trigger_data()
    {
        var kernel = CreateKernel(Tool("Echo", () => Record("done")));
        var dispatch = CreateDispatch(Step(1, "Echo"));

        await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        _reports[1].TriggerEventData[AutomationRunTriggerKeys.ParentRunId].ShouldBe(dispatch.ParentRunId.ToString());
    }

    [Fact]
    public async Task Dispatch_should_report_a_failed_step()
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")));
        var dispatch = CreateDispatch(Step(1, "Fail"));

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AutomationRunStatus.Failed);
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("boom");
        _reports[1].Status.ShouldBe(AutomationRunStatus.Failed);
        _reports[1].Steps.ShouldHaveSingleItem().Status.ShouldBe(AutomationStepStatus.Failed);
    }

    [Fact]
    public async Task Dispatch_should_stop_the_step_when_its_run_is_cancelled()
    {
        var kernel = CreateKernel(
            Tool("Hang", async (CancellationToken token) => await Task.Delay(Timeout.Infinite, token))
        );
        var dispatch = CreateDispatch(Step(1, "Hang"));

        var execution = _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);
        _runCancellations.Cancel(dispatch.RunId);
        var result = await execution;

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AutomationRunStatus.Cancelled);
    }

    private AgentDto CreateAgent() =>
        new() { Name = "Target", Description = "Target agent", ModelConfig = new AgentModelConfigDto() };

    private static AgentStepDispatchDto CreateDispatch(
        AutomationStepDto step,
        params AutomationStepResumeData[] previousResults) =>
        new()
        {
            TargetAgentId = Guid.NewGuid(),
            SourceAgentId = Guid.NewGuid(),
            AutomationId = Guid.NewGuid(),
            AutomationName = "Nightly",
            Step = step,
            RunId = Guid.NewGuid(),
            ParentRunId = Guid.NewGuid(),
            PreviousStepResults = [.. previousResults]
        };

    private string Record(string name)
    {
        lock (_calls)
        {
            _calls.Add(name);
        }

        return name;
    }

    private static KernelFunction Tool(string name, Delegate body) =>
        KernelFunctionFactory.CreateFromMethod(
            body,
            new KernelFunctionFromMethodOptions { FunctionName = name }
        );

    private static Kernel CreateKernel(params KernelFunction[] functions)
    {
        var kernel = new Kernel();
        kernel.ImportPluginFromFunctions("Local", functions);
        kernel.FunctionInvocationFilters.Add(new AutomationRunRecorderFilter());

        return kernel;
    }

    private static AutomationStepDto Step(int order, string action, params (string Name, string Value)[] parameters) =>
        new()
        {
            Order = order,
            Name = $"Step {order}",
            Action = $"Local-{action}",
            ExecutionType = AutomationStepExecutionType.Direct,
            Parameters = [.. parameters.Select(x => new AutomationStepParameterDto { Name = x.Name, Value = x.Value, IsTemplate = true })]
        };
}