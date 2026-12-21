using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Xunit;

namespace OmniAgent.Services;

public class AgentEventHandlerTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly ISingleClientProxy _agentProxy = Substitute.For<ISingleClientProxy>();
    private readonly IAutomationRunCanceller _canceller = Substitute.For<IAutomationRunCanceller>();
    private readonly AgentEventHandler _handler;
    private readonly Guid _agentId = Guid.NewGuid();

    public AgentEventHandlerTests()
    {
        var hubContext = Substitute.For<IHubContext<AgentHub>>();
        hubContext.Clients.Returns(new SingleAgentHubClients(_agentProxy));

        _handler = new AgentEventHandler(hubContext, _connectionManager, _canceller);
        _connectionManager.AddConnection(ConnectionId, _agentId, Guid.NewGuid());
    }

    [Fact]
    public async Task Cancel_Should_Cancel_The_Server_Run_And_Send_The_Run_Id_To_The_Agent_Connection()
    {
        var runId = Guid.NewGuid();

        await _handler.HandleEventAsync(new AgentRunCancelEventData { AgentId = _agentId, RunId = runId });

        await _canceller.Received(1).CancelByAgentRunAsync(runId);
        await _agentProxy.Received(1).SendCoreAsync(
            "CancelAgentRuns",
            Arg.Is<object?[]>(arguments => arguments.Length == 1 && (Guid?) arguments[0] == runId),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Cancel_All_Should_Send_A_Null_Run_Id()
    {
        await _handler.HandleEventAsync(new AgentRunCancelEventData { AgentId = _agentId });

        await _canceller.DidNotReceive().CancelByAgentRunAsync(Arg.Any<Guid>());
        await _agentProxy.Received(1).SendCoreAsync(
            "CancelAgentRuns",
            Arg.Is<object?[]>(arguments => arguments.Length == 1 && arguments[0] == null),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Events_Should_Be_Dropped_When_The_Agent_Is_Offline()
    {
        await _handler.HandleEventAsync(new AgentRunCancelEventData { AgentId = Guid.NewGuid(), RunId = Guid.NewGuid() });

        await _agentProxy.DidNotReceive().SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
    }

    private sealed class SingleAgentHubClients(ISingleClientProxy agent) : IHubClients
    {
        public IClientProxy All => throw new NotSupportedException();

        public ISingleClientProxy Client(string connectionId) =>
            connectionId == ConnectionId ? agent : throw new InvalidOperationException($"Unexpected connection '{connectionId}'.");

        IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => Client(connectionId);

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

        public IClientProxy Group(string groupName) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }
}