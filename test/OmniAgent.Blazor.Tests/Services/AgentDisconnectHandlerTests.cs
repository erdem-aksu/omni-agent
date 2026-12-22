using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Shouldly;
using Xunit;

namespace OmniAgent.Services;

public class AgentDisconnectHandlerTests
{
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly AgentConnectionManager _connectionManager = new();
    private readonly IAutomationRunCanceller _canceller = Substitute.For<IAutomationRunCanceller>();
    private readonly IAgentPresenceStore _presenceStore = Substitute.For<IAgentPresenceStore>();
    private readonly AgentDisconnectHandler _handler;

    public AgentDisconnectHandlerTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_canceller);
        services.AddSingleton(_presenceStore);

        _handler = new AgentDisconnectHandler(
            _connectionManager,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AgentDisconnectHandler>.Instance
        )
        {
            ChatRunGracePeriod = TimeSpan.FromMilliseconds(10)
        };
    }

    [Fact]
    public async Task Chat_runs_should_end_when_the_agent_does_not_reconnect()
    {
        var cancelled = new TaskCompletionSource<bool>();
        _canceller.When(x => x.CancelAgentChatRunsAsync(_agentId, Arg.Any<CancellationToken>()))
            .Do(_ => cancelled.TrySetResult(true));

        _handler.Schedule(_agentId);

        (await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue();
    }

    [Fact]
    public async Task Chat_runs_should_be_kept_when_the_agent_reconnects_to_this_host()
    {
        _connectionManager.AddConnection("reconnected", _agentId);

        _handler.Schedule(_agentId);
        await Task.Delay(TimeSpan.FromMilliseconds(200));

        await _canceller.DidNotReceive().CancelAgentChatRunsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Chat_runs_should_be_kept_when_another_host_holds_the_agent_connection()
    {
        _presenceStore.GetStatusAsync(_agentId).Returns(AgentPresenceStatus.Online);

        _handler.Schedule(_agentId);
        await Task.Delay(TimeSpan.FromMilliseconds(200));

        await _canceller.DidNotReceive().CancelAgentChatRunsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}