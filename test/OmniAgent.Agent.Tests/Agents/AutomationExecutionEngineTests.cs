using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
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

public class AutomationExecutionEngineTests
{
    private readonly List<string> _calls = [];
    private readonly AutomationStepPromptBuilder _promptBuilder = new();
    private readonly IAgentApprovalGate _approvalGate = Substitute.For<IAgentApprovalGate>();
    private readonly AutomationExecutionEngine _engine;

    public AutomationExecutionEngineTests()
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
                )
            ),
            new AutomationEscalationService(_approvalGate, _promptBuilder),
            new AutomationHumanInputService(_approvalGate, _promptBuilder),
            new AutomationDelegateService(_promptBuilder, new TestStringLocalizer<OmniAgentResource>(), Substitute.For<IClock>()),
            _promptBuilder
        );
    }

    [Fact]
    public async Task Timeout_should_stop_the_run_and_report_it()
    {
        var kernel = CreateKernel(
            Tool(
                "Hang",
                async (CancellationToken token) =>
                {
                    await Task.Delay(Timeout.Infinite, token);

                    return "never";
                }
            ),
            Recorder("B")
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Hang"), Step(2, "B"));
        automation.Timeout = TimeSpan.FromSeconds(1);
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("The automation timed out after 1 seconds");
        context.TimedOut.ShouldBeTrue();
        automation.Status.ShouldBe(AutomationStatus.Failed);
        _calls.ShouldBeEmpty();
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
                    Record("Flaky");

                    return ++attempts == 1 ? throw new InvalidOperationException("first attempt fails") : "ok";
                }
            )
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Flaky"));
        automation.MaxRetries = 1;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["Flaky", "Flaky"]);
        result.StepResults.ShouldHaveSingleItem().RetryCount.ShouldBe(1);
    }

    [Fact]
    public async Task Step_should_not_be_retried_after_a_tool_changed_something_outside_the_agent()
    {
        var kernel = CreateKernel(
            Tool("Send", () => "sent", hasSideEffects: true),
            Tool(
                "SendThenFail",
                async Task<string> (Kernel kernel) =>
                {
                    await kernel.Plugins["Local"]["Send"].InvokeAsync(kernel);
                    Record("SendThenFail");

                    throw new InvalidOperationException("boom");
                }
            )
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "SendThenFail"));
        automation.MaxRetries = 3;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["SendThenFail"]);
        var stepResult = result.StepResults.ShouldHaveSingleItem();
        stepResult.SideEffectCompleted.ShouldBeTrue();
        stepResult.RetryCount.ShouldBe(0);
        stepResult.ErrorMessage.ShouldNotBeNull().ShouldContain("is not retried because a tool had already changed something");
        automation.Steps[0].ErrorMessage.ShouldBe(stepResult.ErrorMessage);
    }

    [Fact]
    public async Task Step_should_be_retried_and_reuse_the_tool_call_that_already_changed_something()
    {
        var sends = 0;
        var kernel = CreateIdempotentKernel(
            Tool(
                "Send",
                () =>
                {
                    sends++;

                    return "sent";
                },
                hasSideEffects: true
            ),
            Tool(
                "SendThenFail",
                async Task<string> (Kernel kernel) =>
                {
                    await kernel.Plugins["Local"]["Send"].InvokeAsync(kernel);
                    Record("SendThenFail");

                    throw new InvalidOperationException("boom");
                }
            )
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "SendThenFail"));
        automation.MaxRetries = 1;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        sends.ShouldBe(1);
        _calls.ShouldBe(["SendThenFail", "SendThenFail"]);
        result.StepResults.ShouldHaveSingleItem().RetryCount.ShouldBe(1);
    }

    [Fact]
    public async Task Read_only_tool_should_not_mark_a_side_effect()
    {
        var kernel = CreateKernel(Tool("Read", () => "data"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Read"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.StepResults.ShouldHaveSingleItem().SideEffectCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task Tool_with_side_effects_should_mark_the_step()
    {
        var kernel = CreateKernel(Tool("Send", () => "sent", hasSideEffects: true));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Send"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        result.StepResults.ShouldHaveSingleItem().SideEffectCompleted.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, new string[0])]
    [InlineData(true, new[] { "B" })]
    public async Task Broken_condition_should_fail_the_step_and_follow_continue_on_failure(
        bool continueOnStepFailure,
        string[] expectedCalls)
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            Step(1, "A", condition: "when the site is down"),
            Step(2, "B")
        );
        automation.ContinueOnStepFailure = continueOnStepFailure;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("Step 1: Failed");
        result.Message.ShouldContain("when the site is down");
        automation.Steps[0].Status.ShouldBe(AgentStepStatus.Failed);
        automation.Steps[0].ErrorMessage.ShouldNotBeNull().ShouldContain("when the site is down");
        _calls.ShouldBe(expectedCalls);
    }

    [Fact]
    public async Task Unmet_condition_should_skip_the_step_without_failing_the_run()
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            Step(1, "A", condition: "1 == 2"),
            Step(2, "B", condition: "1 == 1")
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        result.Message.ShouldNotBeNull().ShouldContain("Step 1: Skipped");
        result.Message.ShouldContain("Step 2: Completed");
        automation.Steps[0].Status.ShouldBe(AgentStepStatus.Skipped);
        _calls.ShouldBe(["B"]);
    }

    [Theory]
    [InlineData(StepExecutionMode.Sequential)]
    [InlineData(StepExecutionMode.Parallel)]
    public async Task Step_should_be_skipped_when_a_dependency_failed(StepExecutionMode mode)
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")), Recorder("B"));
        var automation = CreateAutomation(mode, Step(1, "Fail"), Step(2, "B", [1]));
        automation.ContinueOnStepFailure = true;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("Step 2: Skipped");
        automation.Steps[1].Status.ShouldBe(AgentStepStatus.Skipped);
        _calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(StepExecutionMode.Sequential)]
    [InlineData(StepExecutionMode.Parallel)]
    public async Task Resume_should_skip_seeded_steps_and_only_run_the_remaining_ones(StepExecutionMode mode)
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"), Recorder("C"));
        var automation = CreateAutomation(mode, Step(1, "A"), Step(2, "B"), Step(3, "C"));
        var context = CreateContext(kernel, automation);
        context.AddResumedStepResult(1, StepExecutionResult.CreateSuccess("done"));

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["B", "C"], ignoreOrder: true);
    }

    [Fact]
    public async Task Resume_should_not_run_a_step_that_already_completed_a_side_effect()
    {
        var kernel = CreateKernel(Recorder("Send"), Recorder("After"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Send"), Step(2, "After"));
        var context = CreateContext(kernel, automation);
        var failed = StepExecutionResult.CreateFailure("boom");
        failed.SideEffectCompleted = true;
        context.AddResumedStepResult(1, failed);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeFalse();
        _calls.ShouldBeEmpty();
        result.StepResults.First().ErrorMessage.ShouldNotBeNull().ShouldContain("not run again");
    }

    [Fact]
    public async Task Resume_should_expose_seeded_results_to_for_each()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            Step(1, "List"),
            new AutomationStepDto
            {
                Order = 2,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                Dependencies = [1],
                ForEachItems = "{{Step1.Result}}",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}", IsTemplate = true }]
            }
        );
        var context = CreateContext(kernel, automation);
        context.AddResumedStepResult(1, StepExecutionResult.CreateSuccess("[\"x\",\"y\"]"));

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["x", "y"]);
    }

    [Fact]
    public async Task Resume_should_expose_seeded_results_to_conditions_and_templates()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            Step(1, "Seed"),
            new AutomationStepDto
            {
                Order = 2,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                Dependencies = [1],
                Condition = "StepResults.Step1.Success",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Step1.Result}}", IsTemplate = true }]
            }
        );
        var context = CreateContext(kernel, automation);
        context.AddResumedStepResult(1, StepExecutionResult.CreateSuccess("hello"));

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["hello"]);
    }

    [Fact]
    public async Task Sequential_mode_should_follow_step_order_instead_of_list_position()
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"), Recorder("C"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(3, "C"), Step(1, "A"), Step(2, "B"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["A", "B", "C"]);
    }

    [Theory]
    [InlineData(false, new string[0])]
    [InlineData(true, new[] { "B" })]
    public async Task Sequential_mode_should_stop_at_the_first_failure_unless_told_to_continue(
        bool continueOnStepFailure,
        string[] expectedCalls)
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")), Recorder("B"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Fail"), Step(2, "B"));
        automation.ContinueOnStepFailure = continueOnStepFailure;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.StepResults.Count.ShouldBe(expectedCalls.Length + 1);
        _calls.ShouldBe(expectedCalls);
    }

    [Fact]
    public async Task Parallel_mode_should_run_independent_steps_at_the_same_time()
    {
        var arrived = 0;
        var bothArrived = new TaskCompletionSource();

        async Task<string> MeetAsync()
        {
            if (Interlocked.Increment(ref arrived) == 2)
            {
                bothArrived.SetResult();
            }

            await bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

            return "met";
        }

        var kernel = CreateKernel(Tool("One", MeetAsync), Tool("Two", MeetAsync));
        var automation = CreateAutomation(StepExecutionMode.Parallel, Step(1, "One"), Step(2, "Two"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        result.CompletedSteps.ShouldBe(2);
    }

    [Fact]
    public async Task Parallel_mode_should_wait_for_dependencies()
    {
        var kernel = CreateKernel(
            Tool(
                "Slow",
                async () =>
                {
                    await Task.Delay(300);

                    return Record("A");
                }
            ),
            Recorder("B")
        );
        var automation = CreateAutomation(StepExecutionMode.Parallel, Step(2, "B", [1]), Step(1, "Slow"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["A", "B"]);
    }

    [Fact]
    public async Task Parallel_mode_should_reject_circular_dependencies()
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"));
        var automation = CreateAutomation(StepExecutionMode.Parallel, Step(1, "A", [2]), Step(2, "B", [1]));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("Circular dependencies detected");
        _calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(StepExecutionMode.Sequential)]
    [InlineData(StepExecutionMode.Parallel)]
    public async Task Duplicate_step_orders_should_fail_the_run(StepExecutionMode mode)
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"));
        var automation = CreateAutomation(mode, Step(1, "A"), Step(1, "B"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Message.ShouldBe("Step orders must be unique.");
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Unknown_step_mode_should_fail_the_run()
    {
        var kernel = CreateKernel(Recorder("A"));
        var automation = CreateAutomation((StepExecutionMode) 99, Step(1, "A"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("Unknown step execution mode");
    }

    [Fact]
    public async Task Completed_run_should_report_its_status_and_the_recorded_tool_calls()
    {
        var kernel = CreateKernel(Recorder("A"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "A"));
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Status.ShouldBe(AgentRunStatus.Completed);
        result.ErrorMessage.ShouldBeNull();
        var run = AgentRunReport.CreateFinished(context, result);
        var step = run.Steps.ShouldHaveSingleItem();
        step.Status.ShouldBe(AgentStepStatus.Completed);
        step.ToolCalls.ShouldHaveSingleItem().FunctionName.ShouldBe("A");
        run.ToolCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Failed_run_should_report_the_failed_step_error()
    {
        var kernel = CreateKernel(Tool("Boom", string () => throw new InvalidOperationException("boom")));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Boom"));
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Status.ShouldBe(AgentRunStatus.Failed);
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("boom");
        AgentRunReport.CreateFinished(context, result).Steps.ShouldHaveSingleItem().ToolCalls.ShouldHaveSingleItem().Success.ShouldBeFalse();
    }

    [Fact]
    public async Task Timed_out_run_should_report_the_timed_out_status()
    {
        var kernel = CreateKernel(Tool("Hang", async (CancellationToken token) => await Task.Delay(Timeout.Infinite, token)));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Hang"));
        automation.Timeout = TimeSpan.FromSeconds(1);

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Status.ShouldBe(AgentRunStatus.TimedOut);
    }

    [Fact]
    public async Task Cancelled_run_should_report_the_cancelled_status()
    {
        var kernel = CreateKernel(Tool("Hang", async (CancellationToken token) => await Task.Delay(Timeout.Infinite, token)));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Hang"));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation), cancellation.Token);

        result.Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    [Fact]
    public async Task Tool_call_limit_should_stop_the_run_with_the_budget_exceeded_status()
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("B"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "A"), Step(2, "B"));
        automation.MaxToolCalls = 1;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        result.Status.ShouldBe(AgentRunStatus.BudgetExceeded);
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("tool call limit");
        _calls.ShouldBe(["A"]);
    }

    [Fact]
    public async Task For_each_should_run_the_step_once_per_item_with_the_item_data()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                ForEachItems = "[\"a\", \"b\"]",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}-{{ItemIndex}}", IsTemplate = true }]
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["a-0", "b-1"]);
        var stepResult = result.StepResults.Single();
        stepResult.Result.ShouldNotBeNull().ShouldContain("Item 1");
        stepResult.Result.ShouldContain("Item 2");
    }

    [Fact]
    public async Task For_each_should_resolve_the_items_from_a_dependency_result()
    {
        var kernel = CreateKernel(
            Tool("List", () => Record("[\"x\",\"y\"]")),
            Tool("Echo", (string text) => Record(text))
        );
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            Step(1, "List"),
            new AutomationStepDto
            {
                Order = 2,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                Dependencies = [1],
                ForEachItems = "{{Step1.Result}}",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}", IsTemplate = true }]
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["[\"x\",\"y\"]", "x", "y"]);
    }

    [Fact]
    public async Task For_each_should_expose_the_fields_of_json_object_items()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                ForEachItems = "[{\"name\": \"a\"}, {\"name\": \"b\"}]",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item.name}}", IsTemplate = true }]
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["a", "b"]);
    }

    [Fact]
    public async Task For_each_should_stop_at_the_first_failed_item()
    {
        var kernel = CreateKernel(
            Tool(
                "Flaky",
                (string text) => text == "b" ? throw new InvalidOperationException("boom") : Record(text)
            )
        );
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Flaky",
                Action = "Local-Flaky",
                ExecutionType = AutomationStepExecutionType.Direct,
                ForEachItems = "[\"a\", \"b\", \"c\"]",
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}", IsTemplate = true }]
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["a"]);
        result.StepResults.Single().ErrorMessage.ShouldNotBeNull().ShouldContain("Item 2 of 3");
    }

    [Fact]
    public async Task Human_input_should_return_the_answer_as_the_step_result()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns("42");
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Ask",
                Description = "Which number?",
                ExecutionType = AutomationStepExecutionType.HumanInput
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernel(), automation));

        result.Success.ShouldBeTrue();
        result.StepResults.Single().Result.ShouldBe("42");
    }

    [Fact]
    public async Task Human_input_should_fail_when_the_approver_gives_no_answer()
    {
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Ask",
                Description = "Which number?",
                ExecutionType = AutomationStepExecutionType.HumanInput
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernel(), automation));

        result.Success.ShouldBeFalse();
        result.StepResults.Single().ErrorMessage.ShouldNotBeNull().ShouldContain("without an answer");
    }

    [Fact]
    public async Task For_each_should_render_the_item_into_the_human_input_question()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns("ok");
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Ask",
                Description = "What about {{ItemText}}?",
                ExecutionType = AutomationStepExecutionType.HumanInput,
                ForEachItems = "[\"a\", \"b\"]"
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernel(), automation));

        result.Success.ShouldBeTrue();
        await _approvalGate.Received(1).EnsureAnsweredAsync(
            Arg.Is<string>(x => x.Contains("What about a?")),
            Arg.Any<string?>(),
            Arg.Any<int>()
        );
        await _approvalGate.Received(1).EnsureAnsweredAsync(
            Arg.Is<string>(x => x.Contains("What about b?")),
            Arg.Any<string?>(),
            Arg.Any<int>()
        );
    }

    [Fact]
    public async Task Delegate_step_should_return_the_target_result_and_run_ids()
    {
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        var messaging = CreateMessaging(
            new AutomationDelegationResult { Success = true, Result = "the target output", Runs = [run] }
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, DelegateStep());

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernelWith(messaging), automation));

        result.Success.ShouldBeTrue();
        var stepResult = result.StepResults.Single();
        stepResult.Result.ShouldBe("the target output");
        stepResult.ChildRunIds.ShouldBe([run.RunId]);
    }

    [Fact]
    public async Task Delegate_step_should_fail_with_the_target_error_and_not_be_retried()
    {
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        var messaging = CreateMessaging(
            new AutomationDelegationResult { ErrorMessage = "the target failed", TargetAgentName = "Target", Runs = [run] }
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, DelegateStep());
        automation.MaxRetries = 3;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernelWith(messaging), automation));

        result.Success.ShouldBeFalse();
        var stepResult = result.StepResults.Single();
        stepResult.ErrorMessage.ShouldNotBeNull().ShouldContain("the target failed");
        stepResult.SideEffectCompleted.ShouldBeTrue();
        await messaging
            .Received(1)
            .DelegateAutomationStepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Step_timeout_should_cancel_a_long_step()
    {
        var kernel = CreateKernel(
            Tool(
                "Hang",
                async (CancellationToken token) =>
                {
                    await Task.Delay(Timeout.Infinite, token);

                    return "never";
                }
            ),
            Recorder("B")
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Hang"), Step(2, "B"));
        automation.Steps[0].TimeoutSeconds = 1;
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("The step 'Step 1' timed out after 1 seconds");
        context.TimedOut.ShouldBeFalse();
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Continue_policy_should_keep_the_run_going()
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")), Recorder("B"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Fail"), Step(2, "B"));
        automation.Steps[0].ErrorPolicy = AutomationStepErrorPolicy.Continue;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["B"]);
        result.Message.ShouldNotBeNull().ShouldContain("Step 2: Completed");
        result.StepResults.First().ErrorMessage.ShouldNotBeNull().ShouldContain("Continue error policy");
    }

    [Fact]
    public async Task Compensate_policy_should_run_the_compensation_step_when_the_step_fails()
    {
        var kernel = CreateKernel(Tool("Fail", string () => throw new InvalidOperationException("boom")), Recorder("Cleanup"), Recorder("After"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Fail"), Step(2, "Cleanup"), Step(3, "After"));
        automation.Steps[0].ErrorPolicy = AutomationStepErrorPolicy.Compensate;
        automation.Steps[0].CompensateStepOrder = 2;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["Cleanup"]);
        result.StepResults.First().ErrorMessage.ShouldNotBeNull().ShouldContain("Compensation step 2 ('Step 2') completed");
    }

    [Fact]
    public async Task Compensate_policy_should_not_run_the_compensation_step_when_the_step_succeeds()
    {
        var kernel = CreateKernel(Recorder("A"), Recorder("Cleanup"), Recorder("After"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "A"), Step(2, "Cleanup"), Step(3, "After"));
        automation.Steps[0].ErrorPolicy = AutomationStepErrorPolicy.Compensate;
        automation.Steps[0].CompensateStepOrder = 2;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["A", "Cleanup", "After"]);
        result.StepResults.First().ErrorMessage.ShouldBeNull();
    }

    [Fact]
    public async Task Compensate_policy_should_report_a_failed_compensation_step()
    {
        var kernel = CreateKernel(
            Tool("Fail", string () => throw new InvalidOperationException("boom")),
            Tool("Cleanup", string () => throw new InvalidOperationException("cleanup failed"))
        );
        var automation = CreateAutomation(StepExecutionMode.Sequential, Step(1, "Fail"), Step(2, "Cleanup"));
        automation.Steps[0].ErrorPolicy = AutomationStepErrorPolicy.Compensate;
        automation.Steps[0].CompensateStepOrder = 2;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        var errorMessage = result.StepResults.First().ErrorMessage.ShouldNotBeNull();
        errorMessage.ShouldContain("Compensation step 2 ('Step 2') failed");
        errorMessage.ShouldContain("cleanup failed");
    }

    [Fact]
    public async Task Retry_prompt_should_contain_the_previous_error()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new FlakyChat(histories));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "AI",
                Description = "Do it",
                ExecutionType = AutomationStepExecutionType.AIAssisted
            }
        );
        automation.MaxRetries = 1;

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        histories.Count.ShouldBe(2);
        histories[0].ShouldNotContain(x => x.Contains("first attempt fails"));
        histories[1].Last().ShouldContain("first attempt fails");
    }

    [Fact]
    public async Task Goal_should_complete_when_the_first_round_meets_it()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new GoalChat(histories, "done"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, GoalStep("done"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        histories.Count.ShouldBe(1);
        result.StepResults.ShouldHaveSingleItem().Result.ShouldBe("done");
    }

    [Fact]
    public async Task Goal_should_continue_with_a_corrective_prompt_until_it_is_met()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new GoalChat(histories, "not yet", "ok"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, GoalStep("ok"));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        histories.Count.ShouldBe(2);
        histories[1].ShouldContain(x => x.Contains("Success Criterion Not Met"));
        histories[1].ShouldContain(x => x.Contains("not yet"));
        result.StepResults.ShouldHaveSingleItem().Result.ShouldBe("ok");
    }

    [Fact]
    public async Task Goal_should_fail_when_the_extra_rounds_are_exhausted()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new GoalChat(histories, "never"));
        var automation = CreateAutomation(StepExecutionMode.Sequential, GoalStep("ok", maxGoalRounds: 1));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        histories.Count.ShouldBe(2);
        result.StepResults.ShouldHaveSingleItem().ErrorMessage.ShouldNotBeNull().ShouldContain("not met after 1 extra round");
    }

    [Fact]
    public async Task Goal_round_should_respect_the_step_timeout()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new HangingGoalChat(histories));
        var automation = CreateAutomation(StepExecutionMode.Sequential, GoalStep("ok"));
        automation.Steps[0].TimeoutSeconds = 1;
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeFalse();
        result.Message.ShouldNotBeNull().ShouldContain("timed out after 1 seconds");
        context.TimedOut.ShouldBeFalse();
        histories.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Goal_round_should_stop_when_the_run_is_cancelled()
    {
        var histories = new List<List<string>>();
        var kernel = CreateKernelWithChat(new HangingGoalChat(histories));
        var automation = CreateAutomation(StepExecutionMode.Sequential, GoalStep("ok"));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation), cancellation.Token);

        result.Status.ShouldBe(AgentRunStatus.Cancelled);
        histories.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Loop_should_repeat_its_body_until_the_condition_is_met()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            LoopStart(1, 2, maxIterations: 5, untilCondition: "StepResults.Step2.Result == \"3\""),
            EchoStep(2),
            EchoStep(3, "{{Step2.Result}}-{{LoopIterations.1.Results.Step2.Result}}-{{Loop1.Count}}")
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["1", "2", "3", "3-2-3"]);
    }

    [Fact]
    public async Task Loop_should_stop_at_the_max_iterations_and_keep_the_iteration_results()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            LoopStart(1, 2, maxIterations: 3, untilCondition: "1 == 2"),
            EchoStep(2)
        );
        var context = CreateContext(kernel, automation);

        var result = await _engine.ExecuteAutomationAsync(context);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["1", "2", "3"]);
        result.StepResults.First().Result.ShouldNotBeNull().ShouldContain("3 iteration(s)");
        context.LoopIterations.Count.ShouldBe(3);
        context.LoopIterations.Select(x => x.Number).ShouldBe([1, 2, 3]);
        context.LoopIterations[1].StepResults[2].Result.ShouldBe("2");
    }

    [Fact]
    public async Task Loop_until_condition_should_see_the_iteration_data()
    {
        var kernel = CreateKernel(Tool("Echo", (string text) => Record(text)));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            LoopStart(1, 2, maxIterations: 10, untilCondition: "{{LoopIteration.Index}} >= 1"),
            EchoStep(2)
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["1", "2"]);
    }

    [Theory]
    [InlineData(AutomationStepErrorPolicy.Stop, new[] { "1" })]
    [InlineData(AutomationStepErrorPolicy.Continue, new[] { "1", "3" })]
    public async Task Loop_body_failure_should_follow_the_error_policy(
        AutomationStepErrorPolicy policy,
        string[] expectedCalls)
    {
        var kernel = CreateKernel(
            Tool("Echo", (string text) => text == "2" ? throw new InvalidOperationException("boom") : Record(text))
        );
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            LoopStart(1, 2, maxIterations: 3),
            EchoStep(2)
        );
        automation.Steps[1].ErrorPolicy = policy;
        var context = CreateContext(kernel, automation);

        await _engine.ExecuteAutomationAsync(context);

        _calls.ShouldBe(expectedCalls);
        context.LoopIterations.Count.ShouldBe(policy == AutomationStepErrorPolicy.Continue ? 3 : 1);
    }

    [Fact]
    public async Task Parallel_for_each_should_keep_item_order_and_respect_the_concurrency_limit()
    {
        var active = 0;
        var maxActive = 0;
        var gate = new object();
        var kernel = CreateKernel(
            Tool(
                "Echo",
                async (string text) =>
                {
                    var current = Interlocked.Increment(ref active);
                    lock (gate)
                    {
                        maxActive = Math.Max(maxActive, current);
                    }

                    await Task.Delay(100);
                    Interlocked.Decrement(ref active);

                    return Record(text);
                }
            )
        );
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                ForEachItems = "[\"a\", \"b\", \"c\", \"d\"]",
                MaxConcurrency = 2,
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}", IsTemplate = true }]
            }
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        maxActive.ShouldBe(2);
        result.StepResults.Single().Result.ShouldBe("Item 1: a\n---\nItem 2: b\n---\nItem 3: c\n---\nItem 4: d");
    }

    [Fact]
    public async Task Parallel_for_each_failure_should_follow_the_continue_policy()
    {
        var kernel = CreateKernel(
            Tool("Echo", (string text) => text == "b" ? throw new InvalidOperationException("boom") : Record(text)),
            Recorder("After")
        );
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Echo",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct,
                ForEachItems = "[\"a\", \"b\"]",
                MaxConcurrency = 2,
                ErrorPolicy = AutomationStepErrorPolicy.Continue,
                Parameters = [new AutomationStepParameterDto { Name = "text", Value = "{{Item}}", IsTemplate = true }]
            },
            Step(2, "After")
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["a", "After"]);
        result.StepResults.First().ErrorMessage.ShouldNotBeNull().ShouldContain("Item 2 of 2 failed");
    }

    [Fact]
    public async Task Wait_step_should_delay_the_next_step()
    {
        var kernel = CreateKernel(Recorder("B"));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Wait",
                ExecutionType = AutomationStepExecutionType.Wait,
                WaitSeconds = 1
            },
            Step(2, "B")
        );
        var stopwatch = Stopwatch.StartNew();

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["B"]);
        stopwatch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
    }

    [Fact]
    public async Task Wait_until_should_finish_when_the_condition_is_met()
    {
        var kernel = CreateKernel(Recorder("B"));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Wait",
                ExecutionType = AutomationStepExecutionType.Wait,
                WaitUntilCondition = "1 == 1",
                WaitTimeoutSeconds = 5
            },
            Step(2, "B")
        );

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["B"]);
    }

    [Fact]
    public async Task Wait_until_should_time_out_when_the_condition_is_never_met()
    {
        var kernel = CreateKernel(Recorder("B"));
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Wait",
                ExecutionType = AutomationStepExecutionType.Wait,
                WaitUntilCondition = "1 == 2",
                WaitTimeoutSeconds = 1,
                ErrorPolicy = AutomationStepErrorPolicy.Continue
            },
            Step(2, "B")
        );
        var stopwatch = Stopwatch.StartNew();

        var result = await _engine.ExecuteAutomationAsync(CreateContext(kernel, automation));

        result.Success.ShouldBeFalse();
        _calls.ShouldBe(["B"]);
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
        result.StepResults.First().ErrorMessage.ShouldNotBeNull().ShouldContain("not met within 1 seconds");
    }

    [Fact]
    public async Task Wait_step_should_be_cancellable()
    {
        var automation = CreateAutomation(
            StepExecutionMode.Sequential,
            new AutomationStepDto
            {
                Order = 1,
                Name = "Wait",
                ExecutionType = AutomationStepExecutionType.Wait,
                WaitSeconds = 30
            }
        );
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var result = await _engine.ExecuteAutomationAsync(CreateContext(CreateKernel(), automation), cancellation.Token);

        result.Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    private static AutomationStepDto GoalStep(string expectedResult, int? maxGoalRounds = 3) =>
        new()
        {
            Order = 1,
            Name = "AI",
            Description = "Do it",
            ExecutionType = AutomationStepExecutionType.AIAssisted,
            GoalCondition = $"StepResults.Step1.Result == \"{expectedResult}\"",
            MaxGoalRounds = maxGoalRounds
        };

    private static AutomationStepDto LoopStart(int order, int endOrder, int maxIterations, string? untilCondition = null) =>
        new()
        {
            Order = order,
            Name = $"Loop {order}",
            ExecutionType = AutomationStepExecutionType.Direct,
            LoopEndOrder = endOrder,
            MaxIterations = maxIterations,
            UntilCondition = untilCondition
        };

    private static AutomationStepDto EchoStep(int order, string template = "{{LoopIteration.Number}}") =>
        new()
        {
            Order = order,
            Name = $"Echo {order}",
            Action = "Local-Echo",
            ExecutionType = AutomationStepExecutionType.Direct,
            Parameters = [new AutomationStepParameterDto { Name = "text", Value = template, IsTemplate = true }]
        };

    private static Kernel CreateKernelWithChat(IChatCompletionService chat)
    {
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton(chat);
        var kernel = builder.Build();
        kernel.FunctionInvocationFilters.Add(new AgentRunRecorderFilter());
        kernel.FunctionInvocationFilters.Add(new SideEffectTrackingFilter());

        return kernel;
    }

    private sealed class FlakyChat(List<List<string>> histories) : IChatCompletionService
    {
        private int _calls;

        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            histories.Add(chatHistory.Select(x => x.Content ?? string.Empty).ToList());

            if (++_calls == 1)
            {
                throw new InvalidOperationException("first attempt fails");
            }

            return Task.FromResult<IReadOnlyList<ChatMessageContent>>([new ChatMessageContent(AuthorRole.Assistant, "done")]);
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class GoalChat(List<List<string>> histories, params string[] responses) : IChatCompletionService
    {
        private int _calls;

        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            histories.Add(chatHistory.Select(x => x.Content ?? string.Empty).ToList());
            var response = responses[Math.Min(_calls++, responses.Length - 1)];

            return Task.FromResult<IReadOnlyList<ChatMessageContent>>([new ChatMessageContent(AuthorRole.Assistant, response)]);
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class HangingGoalChat(List<List<string>> histories) : IChatCompletionService
    {
        private int _calls;

        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            histories.Add(chatHistory.Select(x => x.Content ?? string.Empty).ToList());

            if (_calls++ == 0)
            {
                return [new ChatMessageContent(AuthorRole.Assistant, "not yet")];
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);

            return [];
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static AutomationStepDto DelegateStep() =>
        new()
        {
            Order = 1,
            Name = "Delegate",
            Description = "Do it",
            ExecutionType = AutomationStepExecutionType.DelegateToAgent,
            Parameters =
            [
                new AutomationStepParameterDto
                {
                    Name = AutomationStepParameterNames.DelegateTargetAgentId,
                    Value = Guid.NewGuid().ToString()
                }
            ]
        };

    private static IAgentMessagingPlugin CreateMessaging(AutomationDelegationResult result)
    {
        var messaging = Substitute.For<IAgentMessagingPlugin, IAgentKernelPlugin>();
        messaging
            .DelegateAutomationStepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(result);

        return messaging;
    }

    private static Kernel CreateKernelWith(IAgentMessagingPlugin messaging)
    {
        var kernel = CreateKernel();
        kernel.Data["Plugins"] = new List<IAgentKernelPlugin> { (IAgentKernelPlugin) messaging };

        return kernel;
    }

    private string Record(string name)
    {
        lock (_calls)
        {
            _calls.Add(name);
        }

        return name;
    }

    private KernelFunction Recorder(string name) => Tool(name, () => Record(name));

    private static KernelFunction Tool(string name, Delegate body, bool hasSideEffects = false) =>
        KernelFunctionFactory.CreateFromMethod(
            body,
            new KernelFunctionFromMethodOptions
            {
                FunctionName = name,
                AdditionalMetadata = hasSideEffects
                    ? new ReadOnlyDictionary<string, object?>(
                        new Dictionary<string, object?> { [HasSideEffectsAttribute.MetadataKey] = true }
                    )
                    : null
            }
        );

    private static Kernel CreateKernel(params KernelFunction[] functions) => CreateKernel(false, functions);

    private static Kernel CreateIdempotentKernel(params KernelFunction[] functions) => CreateKernel(true, functions);

    private static Kernel CreateKernel(bool withIdempotency, params KernelFunction[] functions)
    {
        var kernel = new Kernel();
        kernel.ImportPluginFromFunctions("Local", functions);
        kernel.FunctionInvocationFilters.Add(new AgentRunRecorderFilter());

        if (withIdempotency)
        {
            kernel.FunctionInvocationFilters.Add(new ToolIdempotencyFilter());
        }

        kernel.FunctionInvocationFilters.Add(new SideEffectTrackingFilter());

        return kernel;
    }

    private static AutomationStepDto Step(int order, string action, int[]? dependencies = null, string? condition = null) =>
        new()
        {
            Order = order,
            Name = $"Step {order}",
            Action = $"Local-{action}",
            ExecutionType = AutomationStepExecutionType.Direct,
            Dependencies = [.. dependencies ?? []],
            Condition = condition
        };

    private static AutomationDto CreateAutomation(StepExecutionMode mode, params AutomationStepDto[] steps) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Nightly",
            Description = "Runs",
            StepMode = mode,
            MaxRetries = 0,
            Steps = [.. steps]
        };

    private static AutomationExecutionContext CreateContext(Kernel kernel, AutomationDto automation) =>
        new()
        {
            Kernel = kernel,
            Automation = automation,
            Agent = new AgentDto { Name = "Bot", Description = "Bot", ModelConfig = new AgentModelConfigDto() }
        };
}