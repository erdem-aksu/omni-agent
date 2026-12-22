using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using NSubstitute;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.SemanticKernel;
using Shouldly;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationStepExecutionTests
{
    private readonly List<string> _calls = [];
    private readonly AutomationStepPromptBuilder _promptBuilder = new();
    private readonly AutomationExecutionEngine _engine;

    public AutomationStepExecutionTests()
    {
        _engine = new AutomationExecutionEngine(
            new AutomationStepConditionEvaluator(_promptBuilder),
            new AutomationStepExecutor(
                _promptBuilder,
                [],
                new AgentPluginManager(
                    Options.Create(new AgentPluginOptions()),
                    new ServiceCollection().BuildServiceProvider(),
                    Substitute.For<IStringEncryptionService>()
                ),
                new ChatHistoryCompactor(NullLogger<ChatHistoryCompactor>.Instance)
            ),
            new AutomationEscalationService(Substitute.For<IAgentApprovalGate>(), _promptBuilder),
            new AutomationHumanInputService(Substitute.For<IAgentApprovalGate>(), _promptBuilder),
            new AutomationDelegateService(_promptBuilder, new TestStringLocalizer<OmniAgentResource>(), Substitute.For<IClock>()),
            _promptBuilder
        );
    }

    [Fact]
    public async Task Direct_step_should_run_on_the_agent_tools()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var context = CreateContext(kernel, CreateAutomation(Step(1, "Echo", ("text", "hello"))));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Success.ShouldBeTrue();
        result.Result.ShouldBe("hello");
        _calls.ShouldBe(["hello"]);
    }

    [Fact]
    public async Task Failed_step_should_be_retried_and_report_the_retry_count()
    {
        var attempts = 0;
        var kernel = CreateKernel(
            Tool(
                "Flaky",
                () =>
                {
                    if (++attempts == 1)
                    {
                        throw new InvalidOperationException("first attempt fails");
                    }

                    return "done";
                }
            )
        );
        var automation = CreateAutomation(Step(1, "Flaky"));
        automation.MaxRetries = 1;
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteStepAsync(context, automation.Steps[0]);

        result.Success.ShouldBeTrue();
        result.RetryCount.ShouldBe(1);
        attempts.ShouldBe(2);
    }

    [Fact]
    public async Task Failed_ai_condition_should_be_retried_before_failing_the_step()
    {
        var attempts = 0;
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(
            new FlakyChatCompletionService(
                () =>
                {
                    if (++attempts == 1)
                    {
                        throw new InvalidOperationException("condition service failed");
                    }

                    return "true";
                }
            )
        );
        var kernel = builder.Build();
        kernel.ImportPluginFromFunctions("Local", [Tool("Echo", () => Record("ran"))]);
        var step = Step(1, "Echo");
        step.IsConditionAIAssisted = true;
        step.Condition = "the previous step succeeded";
        var automation = CreateAutomation(step);
        automation.MaxRetries = 1;
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteStepAsync(context, automation.Steps[0]);

        result.Success.ShouldBeTrue();
        attempts.ShouldBe(2);
        _calls.ShouldBe(["ran"]);
    }

    [Fact]
    public async Task Non_boolean_ai_condition_answer_should_be_retried_before_failing_the_step()
    {
        var attempts = 0;
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(
            new FlakyChatCompletionService(
                () => ++attempts == 1 ? "maybe" : "true"
            )
        );
        var kernel = builder.Build();
        kernel.ImportPluginFromFunctions("Local", [Tool("Echo", () => Record("ran"))]);
        var step = Step(1, "Echo");
        step.IsConditionAIAssisted = true;
        step.Condition = "the previous step succeeded";
        var automation = CreateAutomation(step);
        automation.MaxRetries = 1;
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteStepAsync(context, automation.Steps[0]);

        result.Success.ShouldBeTrue();
        attempts.ShouldBe(2);
        _calls.ShouldBe(["ran"]);
    }

    [Fact]
    public async Task Non_boolean_ai_condition_answer_should_fail_the_step_with_a_clear_reason()
    {
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(new FlakyChatCompletionService(() => "maybe"));
        var kernel = builder.Build();
        kernel.ImportPluginFromFunctions("Local", [Tool("Echo", () => Record("ran"))]);
        var step = Step(1, "Echo");
        step.IsConditionAIAssisted = true;
        step.Condition = "the previous step succeeded";
        var context = CreateContext(kernel, CreateAutomation(step));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Success.ShouldBeFalse();
        var errorMessage = result.ErrorMessage.ShouldNotBeNull();
        errorMessage.ShouldContain("the previous step succeeded");
        errorMessage.ShouldContain("instead of true or false");
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Unmet_condition_should_skip_the_step()
    {
        var kernel = CreateKernel(Tool("Echo", () => Record("ran")));
        var step = Step(1, "Echo");
        step.Condition = "1 == 2";
        var context = CreateContext(kernel, CreateAutomation(step));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Skipped.ShouldBeTrue();
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task For_each_step_should_run_once_per_item()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var step = Step(1, "Echo", ("text", "{{ItemText}}"));
        step.ForEachItems = "[\"a\",\"b\"]";
        var context = CreateContext(kernel, CreateAutomation(step));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["a", "b"]);
    }

    [Fact]
    public async Task Loop_start_step_should_not_execute_its_action()
    {
        var kernel = CreateKernel(Tool("Echo", () => Record("ran")));
        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "Loop",
            LoopEndOrder = 2,
            MaxIterations = 3
        };
        var context = CreateContext(kernel, CreateAutomation(step, Step(2, "Echo")));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Success.ShouldBeTrue();
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Loop_end_step_should_execute_and_answer_whether_the_until_condition_is_met()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var loopEnd = Step(2, "Echo", ("text", "stop"));
        var context = CreateContext(kernel, CreateAutomation(Step(1, "Echo", ("text", "first")), loopEnd));
        context.LoopStack.Add(
            new AutomationLoopFrame
            {
                LoopStepOrder = 1,
                EndOrder = 2,
                MaxIterations = 3,
                UntilCondition = "StepResults.Step2.Result == \"stop\""
            }
        );

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[1]);

        result.Success.ShouldBeTrue();
        result.LoopCompleted.ShouldBe(true);
        _calls.ShouldBe(["stop"]);
    }

    [Fact]
    public async Task Goal_round_should_continue_until_the_condition_is_met()
    {
        var responses = new Queue<string>(["not yet", "finished"]);
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(new ScriptedChatCompletionService(responses));
        var kernel = builder.Build();
        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "AI",
            Description = "Do it",
            ExecutionType = AutomationStepExecutionType.AIAssisted,
            GoalCondition = "StepResults.Step1.Result == \"finished\"",
            MaxGoalRounds = 2
        };
        var context = CreateContext(kernel, CreateAutomation(step));

        var result = await _engine.ExecuteStepAsync(context, context.Automation.Steps[0]);

        result.Success.ShouldBeTrue();
        responses.ShouldBeEmpty();
    }

    private static AutomationStepDto Step(int order, string action, params (string Name, string Value)[] parameters) =>
        new()
        {
            Order = order,
            Name = $"Step {order}",
            Action = $"Local-{action}",
            ExecutionType = AutomationStepExecutionType.Direct,
            Parameters =
            [
                .. parameters.Select(
                    x => new AutomationStepParameterDto { Name = x.Name, Value = x.Value, IsTemplate = true }
                )
            ]
        };

    private static AutomationDto CreateAutomation(params AutomationStepDto[] steps) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Nightly",
            Description = "Runs",
            UserId = Guid.NewGuid(),
            Type = AutomationType.Manual,
            MaxRetries = 0,
            Steps = steps.ToList()
        };

    private static AutomationExecutionContext CreateContext(Kernel kernel, AutomationDto automation) =>
        new()
        {
            Kernel = kernel,
            Automation = automation,
            Agent = new AgentDto { Name = "Agent", Description = "Agent", ModelConfig = new AgentModelConfigDto() },
            ExecutionStartTime = DateTime.UtcNow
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
        kernel.FunctionInvocationFilters.Add(new AgentRunRecorderFilter());

        return kernel;
    }

    private sealed class FlakyChatCompletionService(Func<string> respond) : IChatCompletionService
    {
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ChatMessageContent>>([new(AuthorRole.Assistant, respond())]);

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class ScriptedChatCompletionService(Queue<string> responses)
        : IChatCompletionService
    {
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ChatMessageContent>>(
                [
                    new(
                        AuthorRole.Assistant,
                        responses.Count > 0 ? responses.Dequeue() : "finished"
                    )
                ]
            );

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}