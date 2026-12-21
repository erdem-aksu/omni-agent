using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Hubs;
using Shouldly;
using Xunit;

namespace OmniAgent.Blazor.Services;

public class AgentEventHandlerTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly ISingleClientProxy _agentProxy = Substitute.For<ISingleClientProxy>();
    private readonly AgentEventHandler _handler;
    private readonly Guid _agentId = Guid.NewGuid();

    public AgentEventHandlerTests()
    {
        var hubContext = Substitute.For<IHubContext<AgentHub>>();
        hubContext.Clients.Returns(new SingleAgentHubClients(_agentProxy));

        _handler = new AgentEventHandler(hubContext, _connectionManager, Substitute.For<IAutomationRunCanceller>());
        _connectionManager.AddConnection(ConnectionId, _agentId, Guid.NewGuid());
    }

    [Fact]
    public async Task Rerun_Should_Send_The_Stored_Trigger_To_The_Agent_Connection()
    {
        var automationId = Guid.NewGuid();
        var eventData = new Dictionary<string, string?> { ["message"] = "hello" };
        var parameters = new Dictionary<string, string?> { ["Name"] = "Ada" };

        await _handler.HandleEventAsync(
            new AutomationRerunEventData
            {
                AgentId = _agentId,
                AutomationId = automationId,
                TriggerEventName = "WebhookReceived",
                EventData = eventData,
                Parameters = parameters
            }
        );

        await _agentProxy.Received(1).SendCoreAsync(
            "RerunAutomation",
            Arg.Is<object?[]>(
                arguments => arguments.Length == 4
                             && (Guid) arguments[0]! == automationId
                             && (string?) arguments[1] == "WebhookReceived"
                             && arguments[2] == eventData
                             && arguments[3] == parameters
            ),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Cancel_Should_Send_The_Run_Id_To_The_Agent_Connection()
    {
        var runId = Guid.NewGuid();

        await _handler.HandleEventAsync(new AgentRunCancelEventData { AgentId = _agentId, RunId = runId });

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
        await _handler.HandleEventAsync(new AutomationRerunEventData { AgentId = Guid.NewGuid(), AutomationId = Guid.NewGuid() });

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