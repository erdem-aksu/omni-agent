using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Localization;
using OmniAgent.Services;
using Shouldly;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentChatCommandHandlerTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly ISingleClientProxy _agentProxy = Substitute.For<ISingleClientProxy>();
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly IAutomationRunStarter _runStarter = Substitute.For<IAutomationRunStarter>();
    private readonly IAutomationRunCanceller _runCanceller = Substitute.For<IAutomationRunCanceller>();
    private readonly ChatHistoryService _historyService = Substitute.For<ChatHistoryService>(null, null, null, null, null);
    private readonly AgentActivityRegistry _activityRegistry = new();
    private readonly AutomationDispatchSignal _dispatchSignal = new();
    private readonly AgentChatCommandHandler _handler;
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public AgentChatCommandHandlerTests()
    {
        var hubContext = Substitute.For<IHubContext<AgentHub>>();
        hubContext.Clients.Returns(new SingleAgentHubClients(_agentProxy));
        _runStarter.StartChatAsync(Arg.Any<ChatRunStartInput>()).Returns(new AutomationRun(Guid.NewGuid()));

        var services = new ServiceCollection()
            .AddSingleton(_runStarter)
            .AddSingleton(_runCanceller)
            .AddSingleton(_historyService)
            .AddSingleton<IStringLocalizer<OmniAgentResource>>(new TestStringLocalizer<OmniAgentResource>());

        _handler = new AgentChatCommandHandler(
            new AgentChatService(
                hubContext,
                _connectionManager,
                _eventBus,
                new AgentChatStreamBatcher(Substitute.For<IDistributedEventBus>()),
                _activityRegistry,
                _dispatchSignal,
                services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<ILogger<AgentChatService>>()
            ),
            _historyService
        );
        _connectionManager.AddConnection(ConnectionId, _agentId, _userId);
    }

    [Fact]
    public async Task A_session_message_should_start_a_run_after_the_history_is_seeded()
    {
        var sessionId = Guid.NewGuid();
        _historyService.GetAsync(sessionId, null).Returns([new ChatHistoryEntry(Guid.NewGuid(), "User: earlier")]);

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Message = "hello"
            }
        );

        Received.InOrder(
            () =>
            {
                _agentProxy.SendCoreAsync("SeedChatHistory", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
                _runStarter.StartChatAsync(
                    Arg.Is<ChatRunStartInput>(
                        x => x.AgentId == _agentId
                             && x.OwnerUserId == _userId
                             && x.ChatSessionId == sessionId
                             && x.EventData["SessionId"] == sessionId.ToString()
                             && x.EventData["MessageText"] == "hello"
                    )
                );
            }
        );
        _agentProxy.ReceivedCalls().Count().ShouldBe(1);
        _activityRegistry.Get(_agentId).ShouldNotBeNull().State.ShouldBe(AgentActivityState.Chatting);
        (await _dispatchSignal.WaitAsync(TimeSpan.Zero, CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_session_message_should_be_marked_delivered_when_the_agent_is_online()
    {
        var sessionId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                HistoryBeforeMessageId = messageId,
                Message = "hello",
                Attachments = [new AgentChatAttachmentEto { MessageId = attachmentId, FileName = "picture.png", ContentType = "Image" }]
            }
        );

        await _historyService.Received(1).MarkDeliveredAsync(
            sessionId,
            Arg.Is<List<Guid>>(ids => ids.Count == 2 && ids.Contains(messageId) && ids.Contains(attachmentId))
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_run_that_cannot_be_started_should_answer_the_session_with_an_error(bool throws)
    {
        var sessionId = Guid.NewGuid();
        _runStarter.StartChatAsync(Arg.Any<ChatRunStartInput>()).Returns(
            throws
                ? Task.FromException<AutomationRun?>(new IOException("database is down"))
                : Task.FromResult<AutomationRun?>(null)
        );

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Message = "hello"
            }
        );

        await _eventBus.Received(1).PublishAsync(
            Arg.Is<AgentChatEventEto>(
                x => x.Type == AgentChatEventType.ChatResponse
                     && x.AgentId == _agentId
                     && x.SessionId == sessionId.ToString()
                     && x.Content == "ChatRunStartFailed"
            ),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
        _activityRegistry.Get(_agentId).ShouldBeNull();
    }

    [Fact]
    public async Task A_cancel_command_should_cancel_the_runs_of_the_session()
    {
        var sessionId = Guid.NewGuid();

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.CancelMessage,
                AgentId = _agentId,
                SessionId = sessionId
            }
        );

        await _runCanceller.Received(1).CancelChatSessionRunsAsync(sessionId, _agentId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_attachment_should_be_loaded_from_its_message(bool exists)
    {
        var sessionId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var dataUrl = exists ? "data:image/png;base64,AQID" : null;
        _historyService.GetAttachmentAsync(sessionId, _agentId, messageId).Returns(dataUrl);

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Attachments = [new AgentChatAttachmentEto { MessageId = messageId, FileName = "picture.png", ContentType = "Image" }]
            }
        );

        await _runStarter.Received(1).StartChatAsync(
            Arg.Is<ChatRunStartInput>(
                x => x.EventData["MessageText"] == "[image: picture.png]"
                     && x.EventData["AttachmentData"] == (dataUrl ?? messageId.ToString())
                     && x.EventData["AttachmentName"] == "picture.png"
                     && x.EventData["AttachmentContentType"] == "Image"
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Text_and_attachments_should_share_a_run_when_the_agent_supports_it(bool supported)
    {
        var sessionId = Guid.NewGuid();
        var imageId = Guid.NewGuid();
        var fileId = Guid.NewGuid();
        var started = new List<Dictionary<string, string?>>();
        _connectionManager.AddConnection(ConnectionId, _agentId, _userId, supported);
        _historyService.GetAttachmentAsync(sessionId, _agentId, imageId).Returns("image data");
        _historyService.GetAttachmentAsync(sessionId, _agentId, fileId).Returns("file data");
        _runStarter.StartChatAsync(Arg.Do<ChatRunStartInput>(x => started.Add(x.EventData)))
            .Returns(new AutomationRun(Guid.NewGuid()));

        await _handler.HandleEventAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = _agentId,
                SessionId = sessionId,
                Message = "compare these",
                Attachments =
                [
                    new AgentChatAttachmentEto { MessageId = imageId, FileName = "picture.png", ContentType = "Image" },
                    new AgentChatAttachmentEto { MessageId = fileId, FileName = "notes.txt", ContentType = "File" }
                ]
            }
        );

        started.Count.ShouldBe(supported ? 1 : 2);
        started[0]["MessageText"].ShouldBe("compare these");
        started[0]["AttachmentData"].ShouldBe("image data");
        started[0]["AttachmentName"].ShouldBe("picture.png");

        if (supported)
        {
            started[0]["AttachmentData2"].ShouldBe("file data");
            started[0]["AttachmentName2"].ShouldBe("notes.txt");
            started[0]["AttachmentContentType2"].ShouldBe("File");
        }
        else
        {
            started[0].ShouldNotContainKey("AttachmentData2");
            started[1]["MessageText"].ShouldBe("[file: notes.txt]");
            started[1]["AttachmentData"].ShouldBe("file data");
        }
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
        await _historyService.DidNotReceive().MarkDeliveredAsync(Arg.Any<Guid>(), Arg.Any<List<Guid>>());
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