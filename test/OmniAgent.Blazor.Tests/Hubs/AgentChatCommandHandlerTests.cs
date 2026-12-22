using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Services;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentChatCommandHandlerTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly ISingleClientProxy _agentProxy = Substitute.For<ISingleClientProxy>();
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly AgentChatCommandHandler _handler;
    private readonly Guid _agentId = Guid.NewGuid();

    public AgentChatCommandHandlerTests()
    {
        var hubContext = Substitute.For<IHubContext<AgentHub>>();
        hubContext.Clients.Returns(new SingleAgentHubClients(_agentProxy));

        _handler = new AgentChatCommandHandler(
            new AgentChatService(hubContext, _connectionManager, _eventBus, new AgentChatStreamBatcher(Substitute.For<IDistributedEventBus>())),
            Substitute.For<ChatHistoryService>(null, null, null, null)
        );
        _connectionManager.AddConnection(ConnectionId, _agentId, Guid.NewGuid());
    }

    [Fact]
    public async Task A_session_message_should_be_sent_to_the_agent_connection()
    {
        var sessionId = Guid.NewGuid();

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Message = "hello"
            }
        );

        await _agentProxy.Received(1).SendCoreAsync(
            "ReceiveChatMessage",
            Arg.Is<object?[]>(arguments => arguments.Length == 2 && (string) arguments[0]! == "hello" && (string) arguments[1]! == sessionId.ToString()),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task An_attachment_should_be_sent_to_the_agent_as_a_message_id()
    {
        var sessionId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Attachment = new AgentChatAttachmentEto { MessageId = messageId, FileName = "picture.png", ContentType = "Image" }
            }
        );

        await _agentProxy.Received(1).SendCoreAsync(
            "ReceiveChatAttachment",
            Arg.Is<object?[]>(
                arguments => arguments.SequenceEqual(new object?[] { messageId.ToString(), "picture.png", "Image", sessionId.ToString() })
            ),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task A_command_for_an_offline_agent_should_be_dropped_and_reported_to_the_chat()
    {
        var agentId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = agentId,
                SessionId = sessionId,
                Message = "hello"
            }
        );

        await _agentProxy.DidNotReceive().SendCoreAsync(
            Arg.Any<string>(),
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
        await _eventBus.Received(1).PublishAsync(
            Arg.Is<AgentChatEventEto>(
                chatEvent => chatEvent.Type == AgentChatEventType.AgentOffline
                             && chatEvent.AgentId == agentId
                             && chatEvent.SessionId == sessionId.ToString()
            ),
            Arg.Any<bool>(),
            Arg.Any<bool>()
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