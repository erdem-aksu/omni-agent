using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ToolPolicyFilterTests
{
    [Fact]
    public async Task Allow_rule_should_bypass_required_approval_and_record_the_rule()
    {
        var gate = new FakeApprovalGate();
        var auditor = new FakeAuditor();
        var agentId = Guid.NewGuid();
        var (kernel, function, calls) = CreateKernel(listed: true);
        kernel.Data["AgentId"] = agentId;
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.Allow, "Allow deletes", "Server", "Delete*")
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate, auditor));

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });

        gate.Actions.ShouldBeEmpty();
        calls.Count.ShouldBe(1);
        auditor.Entries.ShouldHaveSingleItem().ShouldContain("allowed without approval by tool policy rule #1 'Allow deletes'");
    }

    [Fact]
    public async Task Deny_rule_should_block_without_asking_and_record_the_rule()
    {
        var gate = new FakeApprovalGate();
        var auditor = new FakeAuditor();
        var (kernel, function, calls) = CreateKernel(listed: false);
        kernel.Data["AgentId"] = Guid.NewGuid();
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.Deny, "Block deletes", "Server", "DeleteItem")
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate, auditor));

        var exception = await Should.ThrowAsync<ArgumentException>(
            () => function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" })
        );

        exception.Message.ShouldContain("blocked by tool policy rule #1 'Block deletes'");
        gate.Actions.ShouldBeEmpty();
        calls.ShouldBeEmpty();
        auditor.Entries.ShouldHaveSingleItem().ShouldContain("denied by tool policy rule #1 'Block deletes'");
    }

    [Fact]
    public async Task RequireApproval_rule_should_ask_even_when_the_tool_is_not_listed()
    {
        var gate = new FakeApprovalGate();
        var (kernel, function, calls) = CreateKernel(listed: false);
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.RequireApproval, "Confirm deletes", "Server", "DeleteItem")
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });

        gate.Actions.ShouldHaveSingleItem().ShouldContain("Server.DeleteItem");
        calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task RequireApproval_rule_should_block_the_tool_when_the_caller_cannot_approve()
    {
        var gate = new RejectingApprovalGate();
        var (kernel, function, calls) = CreateKernel(listed: false);
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.RequireApproval, "Confirm deletes", "Server", "DeleteItem")
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        var exception = await Should.ThrowAsync<ArgumentException>(
            () => function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" })
        );

        exception.Message.ShouldContain("rejected by the approver");
        gate.Actions.ShouldHaveSingleItem().ShouldContain("Server.DeleteItem");
        calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task First_matching_rule_should_decide_without_evaluating_later_rules()
    {
        var gate = new FakeApprovalGate();
        var (kernel, function, calls) = CreateKernel(listed: false);
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.Allow, "Allow first", "Server", "*"),
            CreateRule(ToolPolicyEffect.Deny, "Deny later", "Server", "*")
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });

        gate.Actions.ShouldBeEmpty();
        calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Rule_with_condition_should_only_apply_when_argument_matches()
    {
        var gate = new FakeApprovalGate();
        var (kernel, function, calls) = CreateKernel(listed: true);
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(
                ToolPolicyEffect.Allow,
                "Allow dry mode",
                "Server",
                "DeleteItem",
                condition: new ToolPolicyArgumentCondition
                {
                    ArgumentName = "id",
                    Operator = ToolPolicyOperator.EqualTo,
                    Value = "dry"
                }
            )
        };
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "dry" });
        gate.Actions.ShouldBeEmpty();
        calls.Count.ShouldBe(1);

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });
        gate.Actions.ShouldHaveSingleItem();
        calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Rule_outside_time_window_should_not_apply()
    {
        var gate = new FakeApprovalGate();
        var (kernel, function, calls) = CreateKernel(listed: true);
        kernel.Data[ToolApprovalFilter.PolicyRulesKey] = new List<AgentToolPolicyRule>
        {
            CreateRule(
                ToolPolicyEffect.Allow,
                "Allow business hours",
                "Server",
                "DeleteItem",
                timeWindow: new ToolPolicyTimeWindow
                {
                    StartTime = new TimeSpan(9, 0, 0),
                    EndTime = new TimeSpan(17, 0, 0),
                    TimeZoneId = "UTC"
                }
            )
        };
        var evening = new FixedTimeProvider(new DateTimeOffset(2026, 1, 5, 18, 0, 0, TimeSpan.Zero));
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate, null, evening));

        await function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });

        gate.Actions.ShouldHaveSingleItem();
        calls.Count.ShouldBe(1);
    }

    private static AgentToolPolicyRule CreateRule(
        ToolPolicyEffect effect,
        string name,
        string plugin,
        string function,
        ToolPolicyArgumentCondition? condition = null,
        ToolPolicyTimeWindow? timeWindow = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            IsEnabled = true,
            PluginName = plugin,
            FunctionName = function,
            Effect = effect,
            Condition = condition,
            TimeWindow = timeWindow
        };

    private static (Kernel Kernel, KernelFunction Function, List<string> Calls) CreateKernel(bool listed)
    {
        var calls = new List<string>();
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod((string id) => calls.Add(id), "DeleteItem");
        var plugin = kernel.ImportPluginFromFunctions("Server", [function]);
        var pluginFunction = plugin["DeleteItem"];

        if (listed)
        {
            ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(pluginFunction));
        }

        return (kernel, pluginFunction, calls);
    }

    private sealed class FakeApprovalGate : IAgentApprovalGate
    {
        public List<string> Actions { get; } = [];

        public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
            EnsureApprovedAsync(action, pluginName, 1);

        public Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return Task.CompletedTask;
        }

        public Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return Task.FromResult<string?>("answer");
        }
    }

    private sealed class RejectingApprovalGate : IAgentApprovalGate
    {
        public List<string> Actions { get; } = [];

        public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
            EnsureApprovedAsync(action, pluginName, 1);

        public Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return Task.FromException(new ArgumentException($"Action was rejected by the approver: {action}"));
        }

        public Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return Task.FromException<string?>(new ArgumentException($"Action was rejected by the approver: {action}"));
        }
    }

    private sealed class FakeAuditor : IToolPolicyAuditor
    {
        public List<string> Entries { get; } = [];

        public Task RecordAsync(Guid agentId, string message)
        {
            Entries.Add(message);

            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}