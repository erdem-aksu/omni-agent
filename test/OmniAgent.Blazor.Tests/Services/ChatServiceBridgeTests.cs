using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Services;
using OmniAgent.Chats;
using OmniAgent.Localization;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.Services;

public class ChatServiceBridgeTests
{
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly AgentActivityRegistry _activityRegistry = new();
    private readonly IAgentPresenceStore _presenceStore = Substitute.For<IAgentPresenceStore>();
    private readonly AbpAsyncTimer _sessionCleanupTimer = new();
    private readonly ChatService _chatService;
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _sessionId = Guid.NewGuid();

    public ChatServiceBridgeTests()
    {
        _chatService = new ChatService(
            _eventBus,
            _sessionCleanupTimer,
            _activityRegistry,
            _presenceStore,
            new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<ChatService>>()
        );
    }

    [Fact]
    public async Task A_connected_presence_event_should_notify_the_ui()
    {
        var connected = new List<Guid>();
        _chatService.AgentConnected += connected.Add;

        await _chatService.HandlePresenceAsync(new AgentPresenceEto { AgentId = _agentId, IsConnected = true });

        connected.ShouldBe([_agentId]);
    }

    [Fact]
    public async Task A_disconnected_presence_event_should_clear_the_activity_and_notify_the_ui()
    {
        var disconnected = new List<Guid>();
        _chatService.AgentDisconnected += disconnected.Add;
        _activityRegistry.Report(new AgentActivityDto { AgentId = _agentId });
        _presenceStore.GetStatusAsync(_agentId).Returns(AgentPresenceStatus.Offline);

        await _chatService.HandlePresenceAsync(new AgentPresenceEto { AgentId = _agentId, IsConnected = false });

        disconnected.ShouldBe([_agentId]);
        _activityRegistry.Get(_agentId).ShouldBeNull();
    }

    [Fact]
    public async Task A_disconnected_presence_event_should_be_ignored_while_another_connection_is_online()
    {
        var disconnected = new List<Guid>();
        _chatService.AgentDisconnected += disconnected.Add;
        _presenceStore.GetStatusAsync(_agentId).Returns(AgentPresenceStatus.Online);

        await _chatService.HandlePresenceAsync(new AgentPresenceEto { AgentId = _agentId, IsConnected = false });

        disconnected.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_agent_with_unknown_presence_should_not_be_treated_as_online()
    {
        _presenceStore.GetStatusAsync(_agentId).Returns(AgentPresenceStatus.Unknown);

        (await _chatService.IsAgentOnlineAsync(_agentId)).ShouldBeFalse();
    }

    [Fact]
    public async Task An_agent_chat_event_should_reach_the_registered_session_connection()
    {
        var responses = new List<string>();

        _chatService.RegisterSessionConnection(
            _sessionId,
            _agentId,
            (_, response) =>
            {
                responses.Add(response);

                return Task.CompletedTask;
            },
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _) => Task.CompletedTask
        );

        await _chatService.HandleAgentEventAsync(
            new AgentChatEventEto
            {
                Type = AgentChatEventType.ChatResponse,
                AgentId = _agentId,
                SessionId = _sessionId.ToString(),
                Content = "hello"
            }
        );

        responses.ShouldBe(["hello"]);
    }

    [Fact]
    public async Task An_agent_offline_event_should_reach_the_registered_session_connection()
    {
        var offlineAgents = new List<string>();

        _chatService.RegisterSessionConnection(
            _sessionId,
            _agentId,
            (_, _) => Task.CompletedTask,
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _) => Task.CompletedTask,
            onAgentOffline: agentId =>
            {
                offlineAgents.Add(agentId);

                return Task.CompletedTask;
            }
        );

        await _chatService.HandleAgentEventAsync(
            new AgentChatEventEto
            {
                Type = AgentChatEventType.AgentOffline,
                AgentId = _agentId,
                SessionId = _sessionId.ToString()
            }
        );

        offlineAgents.ShouldBe([_agentId.ToString()]);
    }

    [Fact]
    public async Task An_agent_offline_event_without_a_session_connection_should_be_saved_to_the_session()
    {
        var sessionRepository = Substitute.For<IRepository<ChatSession, Guid>>();
        sessionRepository.FindAsync(_sessionId).ReturnsForAnyArgs(
            Task.FromResult<ChatSession?>(new ChatSession(_sessionId) { AgentId = _agentId })
        );
        var messageRepository = Substitute.For<IRepository<ChatSessionMessage, Guid>>();
        var services = new ServiceCollection();
        services.AddSingleton<IStringLocalizer<OmniAgentResource>>(new TestStringLocalizer<OmniAgentResource>());
        services.AddSingleton(
            new ChatAgentMessageWriter(
                sessionRepository,
                messageRepository,
                Substitute.For<IRepository<ChatSessionParticipant, Guid>>(),
                Substitute.For<IUnitOfWorkManager>()
            )
        );
        var chatService = new ChatService(
            _eventBus,
            new AbpAsyncTimer(),
            _activityRegistry,
            _presenceStore,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<ChatService>>()
        );

        await chatService.HandleAgentEventAsync(
            new AgentChatEventEto
            {
                Type = AgentChatEventType.AgentOffline,
                AgentId = _agentId,
                SessionId = _sessionId.ToString()
            }
        );

        await messageRepository.Received(1).InsertAsync(
            Arg.Is<ChatSessionMessage>(
                message => message.ChatSessionId == _sessionId && message.Content == "ChatAgentOffline"
            ),
            Arg.Any<bool>(),
            Arg.Any<System.Threading.CancellationToken>()
        );
    }

    [Fact]
    public async Task A_redelivered_or_reordered_stream_chunk_should_be_applied_once()
    {
        var chunks = new List<string>();

        _chatService.RegisterSessionConnection(
            _sessionId,
            _agentId,
            (_, _) => Task.CompletedTask,
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _) => Task.CompletedTask,
            onChatStreamChunk: (_, chunk) =>
            {
                chunks.Add(chunk);

                return Task.CompletedTask;
            }
        );

        AgentChatEventEto Chunk(long sequence, string content) =>
            new()
            {
                Type = AgentChatEventType.ChatStreamChunk,
                AgentId = _agentId,
                SessionId = _sessionId.ToString(),
                Content = content,
                Sequence = sequence
            };

        await _chatService.HandleAgentEventAsync(Chunk(2, "Hello"));
        await _chatService.HandleAgentEventAsync(Chunk(2, "Hello"));
        await _chatService.HandleAgentEventAsync(Chunk(1, " older"));

        chunks.ShouldBe(["Hello"]);
    }

    [Fact]
    public async Task A_direct_chat_message_should_be_published_as_an_agent_command()
    {
        _presenceStore.GetStatusAsync(_agentId).Returns(AgentPresenceStatus.Online);

        (await _chatService.SendChatMessageDirectToAgentAsync(_agentId, _sessionId, "hello")).ShouldBeTrue();

        await _eventBus.Received(1).PublishAsync(
            Arg.Is<AgentChatCommandEto>(
                command => command.Type == AgentChatCommandType.SendDirectMessage
                           && command.AgentId == _agentId
                           && command.SessionId == _sessionId
                           && command.Message == "hello"
            ),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
    }

    [Fact]
    public async Task An_activity_event_should_update_the_registry_and_the_ui()
    {
        var updated = new List<AgentActivityDto>();
        _chatService.AgentActivityUpdated += updated.Add;
        var handler = new AgentHubBridgeEventHandler(_chatService, _activityRegistry);
        var activity = new AgentActivityDto { AgentId = _agentId, State = AgentActivityState.Chatting };

        await handler.HandleEventAsync(new AgentActivityChangedEto { Activity = activity });

        _activityRegistry.Get(_agentId).ShouldBe(activity);
        updated.ShouldHaveSingleItem().AgentId.ShouldBe(_agentId);
    }

    [Fact]
    public async Task A_stream_without_a_ui_connection_should_be_saved_as_one_message()
    {
        var sessionRepository = Substitute.For<IRepository<ChatSession, Guid>>();
        sessionRepository.FindAsync(_sessionId).Returns(
            Task.FromResult<ChatSession?>(new ChatSession(_sessionId) { AgentId = _agentId })
        );
        var messageRepository = Substitute.For<IRepository<ChatSessionMessage, Guid>>();
        var services = new ServiceCollection();
        services.AddSingleton(
            new ChatAgentMessageWriter(
                sessionRepository,
                messageRepository,
                Substitute.For<IRepository<ChatSessionParticipant, Guid>>(),
                Substitute.For<IUnitOfWorkManager>()
            )
        );
        var chatService = new ChatService(
            _eventBus,
            new AbpAsyncTimer(),
            _activityRegistry,
            _presenceStore,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<ChatService>>()
        );

        await chatService.HandleAgentEventAsync(
            new AgentChatEventEto
            {
                Type = AgentChatEventType.ChatStreamChunk,
                AgentId = _agentId,
                SessionId = _sessionId.ToString(),
                Content = "chunk"
            }
        );

        await chatService.HandleAgentEventAsync(
            new AgentChatEventEto
            {
                Type = AgentChatEventType.ChatStreamEnd,
                AgentId = _agentId,
                SessionId = _sessionId.ToString()
            }
        );

        await messageRepository.Received(1).InsertAsync(
            Arg.Is<ChatSessionMessage>(
                message => message.ChatSessionId == _sessionId
                           && message.AgentId == _agentId
                           && message.Content == "chunk"
            ),
            Arg.Any<bool>(),
            Arg.Any<System.Threading.CancellationToken>()
        );
    }
}