using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunTrackerTests
{
    [Fact]
    public async Task Repeated_side_effect_call_should_reuse_the_result()
    {
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        var executions = 0;
        var function = KernelFunctionFactory.CreateFromMethod(() => "sent");

        Task<FunctionResult> Execute()
        {
            executions++;

            return Task.FromResult(new FunctionResult(function));
        }

        var first = await tracker.ExecuteSideEffectOnceAsync("key", Execute);
        var second = await tracker.ExecuteSideEffectOnceAsync("key", Execute);

        executions.ShouldBe(1);
        first.Reused.ShouldBeFalse();
        first.Remembered.ShouldBeTrue();
        second.Reused.ShouldBeTrue();
        second.Remembered.ShouldBeTrue();
        second.Result.ShouldBeSameAs(first.Result);
    }

    [Fact]
    public async Task Failed_side_effect_call_should_run_again()
    {
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        var executions = 0;

        Task<FunctionResult> Fail()
        {
            executions++;

            return Task.FromException<FunctionResult>(new InvalidOperationException("boom"));
        }

        await Should.ThrowAsync<InvalidOperationException>(() => tracker.ExecuteSideEffectOnceAsync("key", Fail));
        await Should.ThrowAsync<InvalidOperationException>(() => tracker.ExecuteSideEffectOnceAsync("key", Fail));

        executions.ShouldBe(2);
    }

    [Fact]
    public void Exceeding_the_token_limit_should_raise_the_callback_once()
    {
        var reasons = new List<string>();
        var tracker = new AutomationRunTracker(new AutomationRunBudget(100, null), reasons.Add);

        tracker.RecordModelRequest(60);
        tracker.ExceededReason.ShouldBeNull();

        tracker.RecordModelRequest(60);
        tracker.RecordModelRequest(60);

        reasons.ShouldHaveSingleItem().ShouldContain("token limit");
        tracker.Tokens.ShouldBe(180);
        Should.Throw<AutomationBudgetExceededException>(() => tracker.ThrowIfExceeded());
    }

    [Fact]
    public void Tool_call_over_the_limit_should_be_refused()
    {
        var tracker = new AutomationRunTracker(new AutomationRunBudget(null, 1));

        tracker.BeginToolCall(new AutomationToolCallRecord { PluginName = "P", FunctionName = "A" });

        Should.Throw<AutomationBudgetExceededException>(
            () => tracker.BeginToolCall(new AutomationToolCallRecord { PluginName = "P", FunctionName = "B" })
        );
        tracker.ToolCalls.ShouldHaveSingleItem().FunctionName.ShouldBe("A");
    }

    [Fact]
    public void Unmeasured_tokens_should_stop_a_run_that_has_a_token_limit()
    {
        var tracker = new AutomationRunTracker(new AutomationRunBudget(100, null));

        Should.Throw<AutomationBudgetExceededException>(() => tracker.RequireMeasuredTokens(1));
    }

    [Fact]
    public void Unmeasured_tokens_should_be_allowed_without_a_token_limit()
    {
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);

        Should.NotThrow(() => tracker.RequireMeasuredTokens(3));
    }

    [Fact]
    public void Measured_tokens_should_satisfy_the_check()
    {
        var tracker = new AutomationRunTracker(new AutomationRunBudget(100, null));

        tracker.RecordModelRequest(10);

        Should.NotThrow(() => tracker.RequireMeasuredTokens(1));
    }
}