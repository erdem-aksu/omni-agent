using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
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
    private readonly List<AgentRunDto> _reports = [];
    private readonly AgentRunCancellationRegistry _runCancellations = new();
    private readonly IAgentRunAppService _runAppService = Substitute.For<IAgentRunAppService>();
    private readonly AgentStepCapacityGuard _capacity = new(new ConfigurationBuilder().Build());
    private readonly DispatchedStepExecutor _executor;

    public DispatchedStepExecutorTests()
    {
        var promptBuilder = new AutomationStepPromptBuilder();
        _runAppService
            .ReportRunForClientAsync(Arg.Any<AgentRunDto>())
            .Returns(
                callInfo =>
                {
                    _reports.Add(callInfo.Arg<AgentRunDto>());

                    return Task.FromResult(new AgentRunReportResultDto());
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
                    ),
                    new ChatHistoryCompactor(NullLogger<ChatHistoryCompactor>.Instance)
                ),
                new AutomationEscalationService(Substitute.For<IAgentApprovalGate>(), promptBuilder),
                new AutomationHumanInputService(Substitute.For<IAgentApprovalGate>(), promptBuilder),
                new AutomationDelegateService(promptBuilder, new TestStringLocalizer<OmniAgentResource>(), Substitute.For<IClock>()),
                promptBuilder
            ),
            _runAppService,
            _runCancellations,
            new AgentStepRunRegistry(),
            _capacity,
            new AgentResourceGuard(
                new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Agent:MemoryLimit"] = (1024L * 1024 * 1024).ToString(),
                            ["Agent:MemoryThreshold"] = "100",
                            ["Agent:CpuThreshold"] = "100"
                        }
                    )
                    .Build()
            ),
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
        _reports[0].Status.ShouldBe(AgentRunStatus.Running);
        _reports[0].AutomationId.ShouldBe(dispatch.AutomationId);
        _reports[1].Status.ShouldBe(AgentRunStatus.Completed);
        _reports[1].Steps.ShouldHaveSingleItem().Status.ShouldBe(AgentStepStatus.Completed);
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
    public async Task Dispatch_should_seed_the_trigger_event_data_and_parameters_for_templates()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(Step(1, "Echo", ("text", "{{EventName}}:{{EventData.Path}}:{{UserContext.Name}}")));
        dispatch.TriggerEventName = "FileChanged";
        dispatch.TriggerEventData = new Dictionary<string, string?> { ["Path"] = "invoice.pdf" };
        dispatch.TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" };

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["FileChanged:invoice.pdf:Ada"]);
    }

    [Fact]
    public async Task Dispatch_should_link_the_parent_run_in_the_reported_trigger_data()
    {
        var kernel = CreateKernel(Tool("Echo", () => Record("done")));
        var dispatch = CreateDispatch(Step(1, "Echo"));

        await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        _reports[1].TriggerEventData[AgentRunTriggerKeys.ParentRunId].ShouldBe(dispatch.ParentRunId.ToString());
    }

    [Fact]
    public async Task Dispatch_should_report_a_failed_step()
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")));
        var dispatch = CreateDispatch(Step(1, "Fail"));

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Failed);
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("boom");
        _reports[1].Status.ShouldBe(AgentRunStatus.Failed);
        _reports[1].Steps.ShouldHaveSingleItem().Status.ShouldBe(AgentStepStatus.Failed);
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
        result.Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    [Fact]
    public async Task Dispatch_should_stop_the_step_when_the_invocation_is_cancelled()
    {
        var kernel = CreateKernel(
            Tool("Hang", async (CancellationToken token) => await Task.Delay(Timeout.Infinite, token))
        );
        var dispatch = CreateDispatch(Step(1, "Hang"));
        using var invocation = new CancellationTokenSource();

        var execution = _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), invocation.Token);
        invocation.Cancel();
        var result = await execution;

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    [Fact]
    public async Task Dispatch_should_not_start_the_step_when_the_invocation_is_already_cancelled()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(Step(1, "Echo", ("text", "hello")));
        using var invocation = new CancellationTokenSource();
        invocation.Cancel();

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), invocation.Token);

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Cancelled);
        _calls.ShouldBeEmpty();
        _reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_not_run_a_cancelled_step_again_when_it_is_delivered_twice()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(Step(1, "Echo", ("text", "hello")));
        using var invocation = new CancellationTokenSource();
        invocation.Cancel();

        var cancelled = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), invocation.Token);
        var redelivered = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        cancelled.Status.ShouldBe(AgentRunStatus.Cancelled);
        redelivered.ShouldBeSameAs(cancelled);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_run_a_step_only_once_when_it_is_delivered_twice()
    {
        var calls = 0;
        var started = new TaskCompletionSource<bool>();
        var release = new TaskCompletionSource<bool>();
        var kernel = CreateKernel(
            Tool(
                "Slow",
                async () =>
                {
                    Interlocked.Increment(ref calls);
                    started.TrySetResult(true);
                    await release.Task;

                    return "done";
                }
            )
        );
        var dispatch = CreateDispatch(Step(1, "Slow"));

        var first = _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);
        await started.Task;
        var second = _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);
        release.TrySetResult(true);

        var results = await Task.WhenAll(first, second);

        results[0].ShouldBeSameAs(results[1]);
        calls.ShouldBe(1);
    }

    [Fact]
    public async Task Dispatch_should_not_run_a_step_that_started_before_the_agent_restarted()
    {
        _runAppService
            .ReportRunForClientAsync(Arg.Any<AgentRunDto>())
            .Returns(new AgentRunReportResultDto { AlreadyStarted = true });
        var kernel = CreateKernel(Tool("Echo", () => Record("done")));

        var result = await _executor.ExecuteAsync(CreateDispatch(Step(1, "Echo")), kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Failed);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_return_the_stored_result_of_a_step_that_already_finished()
    {
        var stored = new AgentStepDispatchResultDto
        {
            RunId = Guid.NewGuid(),
            Success = true,
            Status = AgentRunStatus.Completed,
            Result = "stored"
        };
        _runAppService
            .ReportRunForClientAsync(Arg.Any<AgentRunDto>())
            .Returns(new AgentRunReportResultDto { AlreadyStarted = true, ExistingStepResult = stored });
        var kernel = CreateKernel(Tool("Echo", () => Record("done")));

        var result = await _executor.ExecuteAsync(CreateDispatch(Step(1, "Echo")), kernel, CreateAgent(), CancellationToken.None);

        result.ShouldBeSameAs(stored);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_fail_the_step_when_its_ai_condition_cannot_be_evaluated()
    {
        var kernel = CreateKernel(
            CreateChatService(_ => throw new HttpRequestException("rate limited")),
            Tool("Echo", () => Record("done"))
        );
        var dispatch = CreateDispatch(AiConditionStep());

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.Skipped.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("rate limited");
        _reports[1].Status.ShouldBe(AgentRunStatus.Failed);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_cancel_the_ai_condition_evaluation_with_the_run()
    {
        var started = new TaskCompletionSource<bool>();
        var kernel = CreateKernel(
            CreateChatService(
                async token =>
                {
                    started.TrySetResult(true);
                    await Task.Delay(Timeout.Infinite, token);

                    return [];
                }
            ),
            Tool("Echo", () => Record("done"))
        );
        var dispatch = CreateDispatch(AiConditionStep());

        var execution = _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);
        await started.Task;
        _runCancellations.Cancel(dispatch.RunId);
        var result = await execution.WaitAsync(TimeSpan.FromSeconds(10));

        result.Skipped.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Cancelled);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_heartbeat_the_run_while_the_step_is_running()
    {
        var heartbeat = new TaskCompletionSource<Guid>();
        _runAppService
            .HeartbeatRunForClientAsync(Arg.Any<Guid>())
            .Returns(
                callInfo =>
                {
                    heartbeat.TrySetResult(callInfo.Arg<Guid>());

                    return Task.FromResult(new AgentRunHeartbeatResultDto());
                }
            );
        var kernel = CreateKernel(
            Tool("Slow", async () => (await heartbeat.Task.WaitAsync(TimeSpan.FromSeconds(10))).ToString())
        );
        var dispatch = CreateDispatch(Step(1, "Slow"));
        _executor.HeartbeatInterval = TimeSpan.FromMilliseconds(20);

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeTrue(result.ErrorMessage);
        result.Result.ShouldBe(dispatch.RunId.ToString());
    }

    [Fact]
    public async Task Dispatch_should_stop_the_step_when_the_heartbeat_reports_a_cancelled_run()
    {
        _runAppService
            .HeartbeatRunForClientAsync(Arg.Any<Guid>())
            .Returns(new AgentRunHeartbeatResultDto { Cancelled = true });
        var kernel = CreateKernel(
            Tool("Hang", async (CancellationToken token) => await Task.Delay(Timeout.Infinite, token))
        );
        _executor.HeartbeatInterval = TimeSpan.FromMilliseconds(20);

        var result = await _executor
            .ExecuteAsync(CreateDispatch(Step(1, "Hang")), kernel, CreateAgent(), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    [Fact]
    public async Task Dispatch_should_return_busy_for_an_automation_step_when_the_capacity_is_used_up()
    {
        var kernel = CreateKernel(Tool("Echo", () => Record("done")));
        UseUpCapacity();

        var result = await _executor.ExecuteAsync(CreateDispatch(Step(1, "Echo")), kernel, CreateAgent(), CancellationToken.None);

        result.Busy.ShouldBeTrue();
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_run_an_exempt_step_while_the_capacity_is_used_up()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var dispatch = CreateDispatch(Step(1, "Echo", ("text", "hello")));
        dispatch.CapacityPolicy = RunCapacityPolicy.Exempt;
        UseUpCapacity();

        var result = await _executor.ExecuteAsync(dispatch, kernel, CreateAgent(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["hello"]);
    }

    private void UseUpCapacity()
    {
        while (_capacity.TryAcquire())
        {
        }
    }

    private AgentDto CreateAgent() =>
        new()
        {
            Name = "Target",
            Description = "Target agent",
            Status = AgentStatus.Running,
            ModelConfig = new AgentModelConfigDto()
        };

    private static AgentStepDispatchDto CreateDispatch(
        AutomationStepDto step,
        params AutomationStepResumeData[] previousResults)
    {
        var automationId = Guid.NewGuid();

        return new AgentStepDispatchDto
        {
            TargetAgentId = Guid.NewGuid(),
            AutomationId = automationId,
            AutomationName = "Nightly",
            Step = step,
            Automation = new AutomationDto
            {
                Id = automationId,
                Name = "Nightly",
                Description = "Runs",
                Type = AutomationType.Manual,
                Steps = [step]
            },
            RunId = Guid.NewGuid(),
            ParentRunId = Guid.NewGuid(),
            PreviousStepResults = [.. previousResults]
        };
    }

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
        kernel.FunctionInvocationFilters.Add(new AgentRunRecorderFilter());

        return kernel;
    }

    private static Kernel CreateKernel(IChatCompletionService chatService, params KernelFunction[] functions)
    {
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton(chatService);
        var kernel = builder.Build();
        kernel.ImportPluginFromFunctions("Local", functions);

        return kernel;
    }

    private static IChatCompletionService CreateChatService(
        Func<CancellationToken, Task<IReadOnlyList<ChatMessageContent>>> response)
    {
        var chatService = Substitute.For<IChatCompletionService>();
        chatService
            .GetChatMessageContentsAsync(
                Arg.Any<ChatHistory>(),
                Arg.Any<PromptExecutionSettings>(),
                Arg.Any<Kernel>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo => response(callInfo.Arg<CancellationToken>()));

        return chatService;
    }

    private static AutomationStepDto AiConditionStep()
    {
        var step = Step(1, "Echo");
        step.Condition = "the site is down";
        step.IsConditionAIAssisted = true;

        return step;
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