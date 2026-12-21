using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentMessagingPluginTests
{
    [Fact]
    public async Task Cancelling_a_delegation_should_cancel_the_target_runs()
    {
        var targetAgentId = Guid.NewGuid();
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        var bridge = new FakeHubBridge
        {
            OnInvoke = (method, _) => method switch
            {
                "PrepareAutomationDelegation" => Task.FromResult(Prepared(targetAgentId, run)),
                "DelegateAutomationStepTask" => new TaskCompletionSource<string>().Task,
                _ => Task.FromResult("{}")
            }
        };
        var plugin = new AgentMessagingPlugin();
        await plugin.StartListeningAsync(bridge, CancellationToken.None);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var result = await plugin.DelegateAutomationStepAsync(targetAgentId, "do it", 1, 30, null, cancellation.Token);

        result.Cancelled.ShouldBeTrue();
        result.Runs.ShouldHaveSingleItem().RunId.ShouldBe(run.RunId);

        var cancelCall = bridge.Calls.Where(x => x.Method == "CancelAgentRuns").ShouldHaveSingleItem();
        cancelCall.Arguments[0].ShouldBe(targetAgentId);
        cancelCall.Arguments[1].ShouldBeOfType<string>().ShouldContain(run.RunId.ToString());
    }

    [Fact]
    public async Task A_timed_out_delegation_should_keep_the_target_run_ids()
    {
        var targetAgentId = Guid.NewGuid();
        var run = new AutomationDelegationRun { AutomationId = Guid.NewGuid(), RunId = Guid.NewGuid() };
        var bridge = new FakeHubBridge
        {
            OnInvoke = (method, _) => method switch
            {
                "PrepareAutomationDelegation" => Task.FromResult(Prepared(targetAgentId, run)),
                "DelegateAutomationStepTask" => Task.FromResult(
                    JsonSerializer.Serialize(new AutomationDelegationResult { TimedOut = true, TargetAgentName = "Target" })
                ),
                _ => Task.FromResult("{}")
            }
        };
        var plugin = new AgentMessagingPlugin();
        await plugin.StartListeningAsync(bridge, CancellationToken.None);

        var result = await plugin.DelegateAutomationStepAsync(targetAgentId, "do it", 1, 1, null, CancellationToken.None);

        result.TimedOut.ShouldBeTrue();
        result.Runs.ShouldHaveSingleItem().RunId.ShouldBe(run.RunId);
    }

    [Fact]
    public async Task An_offline_target_should_be_reported_without_delegating()
    {
        var targetAgentId = Guid.NewGuid();
        var bridge = new FakeHubBridge
        {
            OnInvoke = (method, _) => Task.FromResult(
                method == "PrepareAutomationDelegation"
                    ? "{\"error\":\"DelegateTargetOffline\"}"
                    : "{}"
            )
        };
        var plugin = new AgentMessagingPlugin();
        await plugin.StartListeningAsync(bridge, CancellationToken.None);

        var result = await plugin.DelegateAutomationStepAsync(targetAgentId, "do it", 1, 30, null, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("DelegateTargetOffline");
        bridge.Calls.ShouldNotContain(x => x.Method == "DelegateAutomationStepTask");
    }

    [Fact]
    public async Task A_prepare_error_should_be_surfaced()
    {
        var bridge = new FakeHubBridge
        {
            OnInvoke = (method, _) => Task.FromResult(
                method == "PrepareAutomationDelegation" ? "{\"error\":\"DelegateTargetNotShared\"}" : "{}"
            )
        };
        var plugin = new AgentMessagingPlugin();
        await plugin.StartListeningAsync(bridge, CancellationToken.None);

        var result = await plugin.DelegateAutomationStepAsync(Guid.NewGuid(), "do it", 1, 30, null, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("DelegateTargetNotShared");
    }

    private static string Prepared(Guid targetAgentId, AutomationDelegationRun run) =>
        JsonSerializer.Serialize(
            new AutomationDelegationResult
            {
                Success = true,
                TargetAgentId = targetAgentId,
                TargetAgentName = "Target",
                Runs = [run]
            }
        );

    private sealed class FakeHubBridge : IAgentEventPublisher, IAgentHubBridge
    {
        public Func<string, object?[], Task<string>>? OnInvoke { get; set; }

        public List<(string Method, object?[] Arguments)> Calls { get; } = [];

        public Task<string> InvokeAsync(string method, params object?[] arguments)
        {
            Calls.Add((method, arguments));

            return OnInvoke?.Invoke(method, arguments) ?? Task.FromResult("{}");
        }

        public Task PublishEventAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<List<Dictionary<string, object?>>> PublishEventWithResponseAsync(
            string eventName,
            Dictionary<string, string?> eventData,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<Dictionary<string, object?>>());

        public Task PublishAgentEventAsync(
            string eventName,
            Dictionary<string, string?> eventData,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponseAsync(
            string eventName,
            Dictionary<string, string?> eventData,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<Dictionary<string, object?>>());
    }
}