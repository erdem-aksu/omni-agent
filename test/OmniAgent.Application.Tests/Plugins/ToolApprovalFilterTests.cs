using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ToolApprovalFilterTests
{
    [Theory]
    [InlineData(McpToolApprovalMode.Never, null, null, false)]
    [InlineData(McpToolApprovalMode.Always, true, false, true)]
    [InlineData(McpToolApprovalMode.Destructive, null, null, true)]
    [InlineData(McpToolApprovalMode.Destructive, false, true, true)]
    [InlineData(McpToolApprovalMode.Destructive, true, null, false)]
    [InlineData(McpToolApprovalMode.Destructive, false, false, false)]
    public void RequiresApproval_Should_Follow_Mode_And_Annotations(
        McpToolApprovalMode mode,
        bool? readOnlyHint,
        bool? destructiveHint,
        bool expected) =>
        ToolApprovalFilter.RequiresApproval(mode, readOnlyHint, destructiveHint).ShouldBe(expected);

    [Fact]
    public async Task Listed_Tool_Should_Run_Only_After_Approval()
    {
        var gate = new FakeApprovalGate(approve: true);
        var (kernel, function, calls) = CreateKernel(listed: true);

        await InvokeAsync(new ToolApprovalFilter(gate), kernel, function);

        gate.Actions.ShouldHaveSingleItem().ShouldStartWith("Call tool 'Server.DeleteItem' with ");
        gate.Actions[0].ShouldContain("item-7");
        calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Rejected_Tool_Should_Not_Run()
    {
        var gate = new FakeApprovalGate(approve: false);
        var (kernel, function, calls) = CreateKernel(listed: true);

        await Should.ThrowAsync<ArgumentException>(() => InvokeAsync(new ToolApprovalFilter(gate), kernel, function));

        calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Unlisted_Tool_Should_Run_Without_Asking()
    {
        var gate = new FakeApprovalGate(approve: false);
        var (kernel, function, calls) = CreateKernel(listed: false);

        await InvokeAsync(new ToolApprovalFilter(gate), kernel, function);

        gate.Actions.ShouldBeEmpty();
        calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Listed_Tool_Should_Ask_When_Invoked_Directly_Through_The_Kernel()
    {
        var gate = new FakeApprovalGate(approve: false);
        var (kernel, function, calls) = CreateKernel(listed: true);
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await Should.ThrowAsync<ArgumentException>(
            () => kernel.InvokeAsync(function.PluginName!, function.Name, new KernelArguments { ["id"] = "item-7" })
        );

        gate.Actions.ShouldHaveSingleItem();
        calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Long_Value_Should_Not_Hide_The_Other_Arguments()
    {
        var gate = new FakeApprovalGate(approve: true);
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod(
            (string prompt, string? mode) => prompt + mode,
            "Run"
        );
        var plugin = kernel.ImportPluginFromFunctions("Server", [function]);
        ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(plugin["Run"]));
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await plugin["Run"].InvokeAsync(
            kernel,
            new KernelArguments { ["prompt"] = new string('x', 50000), ["mode"] = "danger-mode" }
        );

        var action = gate.Actions.ShouldHaveSingleItem();
        action.ShouldContain("\"mode\":\"danger-mode\"");
        action.ShouldContain("\"prompt\"");
        action.Length.ShouldBeLessThan(4000);
    }

    [Fact]
    public async Task Command_Line_Arguments_Should_Be_Listed_Separately()
    {
        var gate = new FakeApprovalGate(approve: true);
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod(
            (string prompt, string? extra) => prompt + extra,
            new KernelFunctionFromMethodOptions
            {
                FunctionName = "Run",
                AdditionalMetadata = new ReadOnlyDictionary<string, object?>(
                    new Dictionary<string, object?>
                    {
                        [AgentPluginToolApproval.CommandLineArgumentsMetadataKey] = new[] { "extra" }
                    }
                )
            }
        );
        var plugin = kernel.ImportPluginFromFunctions("Server", [function]);
        ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(plugin["Run"]));
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        await plugin["Run"]
            .InvokeAsync(
                kernel,
                new KernelArguments { ["prompt"] = new string('x', 50000), ["extra"] = "--dangerous-flag" }
            );

        var action = gate.Actions.ShouldHaveSingleItem();
        action.ShouldContain("\nCommand-line arguments: {\"extra\":\"--dangerous-flag\"}");
        action[..action.IndexOf('\n')].ShouldNotContain("extra");
    }

    private static (Kernel Kernel, KernelFunction Function, List<string> Calls) CreateKernel(bool listed)
    {
        var calls = new List<string>();
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod((string id) => calls.Add(id), "DeleteItem");
        var plugin = kernel.ImportPluginFromFunctions("Server", [function]);
        var pluginFunction = plugin["DeleteItem"];

        if (listed)
        {
            kernel.Data[ToolApprovalFilter.RequiredFunctionsKey] = new HashSet<string> { ToolApprovalFilter.GetKey(pluginFunction) };
        }

        return (kernel, pluginFunction, calls);
    }

    private static Task InvokeAsync(ToolApprovalFilter filter, Kernel kernel, KernelFunction function)
    {
        kernel.FunctionInvocationFilters.Add(filter);

        return function.InvokeAsync(kernel, new KernelArguments { ["id"] = "item-7" });
    }

    private sealed class FakeApprovalGate(bool approve) : IAgentApprovalGate
    {
        public List<string> Actions { get; } = [];

        public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
            EnsureApprovedAsync(action, pluginName, 1);

        public Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return approve ? Task.CompletedTask : throw new ArgumentException($"Action was rejected by the approver: {action}");
        }

        public Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds)
        {
            Actions.Add(action);

            return approve ? Task.FromResult<string?>("answer") : throw new ArgumentException($"Action was rejected by the approver: {action}");
        }
    }
}