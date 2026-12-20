using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class ToolIdempotencyFilterTests
{
    [Fact]
    public async Task Successful_side_effecting_call_should_be_replayed_instead_of_executed_twice()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            (string message) =>
            {
                executions++;

                return "sent";
            }
        );

        var first = await InvokeAsync(kernel);
        var second = await InvokeAsync(kernel);

        executions.ShouldBe(1);
        first.GetValue<object>().ShouldBe("sent");
        second.GetValue<object>().ShouldBe("sent");
        tracker.ToolCalls.Last().Decision.ShouldBe(AutomationToolCallDecision.Reused);
    }

    [Fact]
    public async Task Read_only_call_should_execute_every_time()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            (string message) =>
            {
                executions++;

                return "read";
            },
            hasSideEffects: false
        );

        await InvokeAsync(kernel);
        await InvokeAsync(kernel);

        executions.ShouldBe(2);
        tracker.ToolCalls.ShouldAllBe(x => x.Decision == AutomationToolCallDecision.None);
    }

    [Fact]
    public async Task Approved_call_should_be_replayed_without_asking_for_approval_again()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var gate = Substitute.For<IAgentApprovalGate>();
        gate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns(Task.CompletedTask);
        var kernel = CreateKernel(
            (string message) =>
            {
                executions++;

                return "sent";
            },
            approval: new ToolApprovalFilter(gate)
        );
        ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(kernel.Plugins["Local"]["Send"]));

        await InvokeAsync(kernel);
        await InvokeAsync(kernel);

        executions.ShouldBe(1);
        await gate.Received(1).EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>());
        tracker.ToolCalls.Select(x => x.Decision).ShouldBe(
            [AutomationToolCallDecision.Approved, AutomationToolCallDecision.Reused]
        );
    }

    [Fact]
    public async Task Denied_call_should_stay_denied_and_never_be_replayed()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var gate = Substitute.For<IAgentApprovalGate>();
        var kernel = CreateKernel(
            (string message) =>
            {
                executions++;

                return "sent";
            },
            approval: new ToolApprovalFilter(gate)
        );
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Block sends",
                IsEnabled = true,
                PluginName = "Local",
                FunctionName = "Send",
                Effect = ToolPolicyEffect.Deny
            }
        };

        await Should.ThrowAsync<ArgumentException>(() => InvokeAsync(kernel));
        await Should.ThrowAsync<ArgumentException>(() => InvokeAsync(kernel));

        executions.ShouldBe(0);
        gate.ReceivedCalls().ShouldBeEmpty();
        tracker.ToolCalls.ShouldAllBe(x => x.Decision == AutomationToolCallDecision.DeniedByPolicy);
    }

    [Fact]
    public async Task Failed_call_should_not_be_remembered()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            string (string message) =>
            {
                executions++;

                throw new InvalidOperationException("boom");
            }
        );

        await Should.ThrowAsync<InvalidOperationException>(() => InvokeAsync(kernel));
        await Should.ThrowAsync<InvalidOperationException>(() => InvokeAsync(kernel));

        executions.ShouldBe(2);
    }

    [Fact]
    public async Task Unkeyable_arguments_should_execute_normally_and_block_retries()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            (Unserializable argument) =>
            {
                executions++;

                return "sent";
            }
        );

        await InvokeSideEffectAsync(kernel, new Unserializable());
        await InvokeSideEffectAsync(kernel, new Unserializable());

        executions.ShouldBe(2);
        scope.SideEffectOccurred.ShouldBeTrue();
        scope.SideEffectsReplayable.ShouldBeFalse();
    }

    [Fact]
    public async Task Parallel_identical_calls_should_execute_once()
    {
        var executions = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            async Task<string> (string message) =>
            {
                Interlocked.Increment(ref executions);
                started.TrySetResult();
                await release.Task;

                return "sent";
            }
        );

        var first = InvokeAsync(kernel);
        await started.Task;
        var second = InvokeAsync(kernel);

        executions.ShouldBe(1);

        release.SetResult();

        (await first).GetValue<object>().ShouldBe("sent");
        (await second).GetValue<object>().ShouldBe("sent");
        executions.ShouldBe(1);
    }

    [Fact]
    public async Task Parallel_duplicate_should_share_the_failure_and_not_execute_again()
    {
        var executions = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            async Task<string> (string message) =>
            {
                Interlocked.Increment(ref executions);
                started.TrySetResult();
                await release.Task;

                throw new InvalidOperationException("boom");
            }
        );

        var first = InvokeAsync(kernel);
        await started.Task;
        var second = InvokeAsync(kernel);

        release.SetResult();

        await Should.ThrowAsync<InvalidOperationException>(() => first);
        await Should.ThrowAsync<InvalidOperationException>(() => second);
        executions.ShouldBe(1);

        await Should.ThrowAsync<InvalidOperationException>(() => InvokeAsync(kernel));
        executions.ShouldBe(2);
    }

    [Fact]
    public async Task Parallel_calls_with_different_arguments_should_all_be_remembered()
    {
        var executions = 0;
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);
        using var scope = AutomationRunContext.Begin(Guid.NewGuid(), tracker);
        var kernel = CreateKernel(
            (string message) =>
            {
                Interlocked.Increment(ref executions);

                return $"sent {message}";
            }
        );

        await Task.WhenAll(
            Enumerable.Range(0, 20).Select(i => Task.Run(() => InvokeAsync(kernel, $"message-{i}")))
        );

        executions.ShouldBe(20);

        foreach (var i in Enumerable.Range(0, 20))
        {
            await InvokeAsync(kernel, $"message-{i}");
        }

        executions.ShouldBe(20);
    }

    private static Task<FunctionResult> InvokeAsync(Kernel kernel, string message = "hello") =>
        kernel.Plugins["Local"]["Send"].InvokeAsync(kernel, new KernelArguments { ["message"] = message });

    private static Task<FunctionResult> InvokeSideEffectAsync(Kernel kernel, Unserializable argument) =>
        kernel.Plugins["Local"]["Send"].InvokeAsync(kernel, new KernelArguments { ["argument"] = argument });

    private static Kernel CreateKernel(
        Delegate body,
        bool hasSideEffects = true,
        IFunctionInvocationFilter? approval = null)
    {
        var kernel = new Kernel();
        kernel.ImportPluginFromFunctions("Local", [Tool(body, hasSideEffects)]);
        kernel.FunctionInvocationFilters.Add(new AutomationRunRecorderFilter());
        kernel.FunctionInvocationFilters.Add(new ToolIdempotencyFilter());

        if (approval != null)
        {
            kernel.FunctionInvocationFilters.Add(approval);
        }

        kernel.FunctionInvocationFilters.Add(new SideEffectTrackingFilter());

        return kernel;
    }

    private static KernelFunction Tool(Delegate body, bool hasSideEffects) =>
        KernelFunctionFactory.CreateFromMethod(
            body,
            new KernelFunctionFromMethodOptions
            {
                FunctionName = "Send",
                AdditionalMetadata = hasSideEffects
                    ? new ReadOnlyDictionary<string, object?>(
                        new Dictionary<string, object?> { [HasSideEffectsAttribute.MetadataKey] = true }
                    )
                    : null
            }
        );

    private sealed class Unserializable
    {
        public string Value => throw new InvalidOperationException("not serializable");
    }
}