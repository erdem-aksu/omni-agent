using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Services;
using Shouldly;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentChatServiceActivityTests
{
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly AgentActivityRegistry _activityRegistry = new();
    private readonly AgentChatService _chatService;
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly ChatHistoryService _historyService = Substitute.For<ChatHistoryService>(null, null, null, null, null);

    public AgentChatServiceActivityTests()
    {
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateScope().ServiceProvider.GetService(typeof(ChatHistoryService)).Returns(_historyService);
        _historyService.HasOpenRunAsync(Arg.Any<Guid>(), _agentId).Returns(true);

        _chatService = new AgentChatService(
            Substitute.For<IHubContext<AgentHub>>(),
            new AgentConnectionManager(),
            _eventBus,
            new AgentChatStreamBatcher(_eventBus),
            _activityRegistry,
            new AutomationDispatchSignal(),
            scopeFactory,
            Substitute.For<ILogger<AgentChatService>>()
        );
    }

    [Fact]
    public async Task A_heartbeat_should_not_replace_a_chat_run_in_progress()
    {
        await _chatService.ReportChatActivityAsync(_agentId, Guid.NewGuid(), AgentActivityState.Chatting, "hello");

        await _chatService.ReportAgentActivityAsync(CreateHeartbeat(AgentActivityState.Listening));

        _activityRegistry.Get(_agentId).ShouldNotBeNull().State.ShouldBe(AgentActivityState.Chatting);
        await _eventBus.Received(1).PublishAsync(
            Arg.Is<AgentActivityChangedEto>(x => x.Activity.State == AgentActivityState.Chatting),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
        await _eventBus.DidNotReceive().PublishAsync(
            Arg.Is<AgentActivityChangedEto>(x => x.Activity.State == AgentActivityState.Listening),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
    }

    [Fact]
    public async Task A_heartbeat_should_keep_a_chat_run_in_progress_from_going_stale()
    {
        var sessionId = Guid.NewGuid();
        await _chatService.ReportChatActivityAsync(_agentId, sessionId, AgentActivityState.Chatting, "hello");
        _activityRegistry.Get(_agentId)!.LastSeenUtc = DateTime.UtcNow.AddSeconds(-80);

        await _chatService.ReportAgentActivityAsync(CreateHeartbeat(AgentActivityState.Listening));

        var activity = _activityRegistry.Get(_agentId).ShouldNotBeNull();
        activity.State.ShouldBe(AgentActivityState.Chatting);
        activity.ChatSessionId.ShouldBe(sessionId);
        (DateTime.UtcNow - activity.LastSeenUtc).ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task A_heartbeat_should_report_the_agent_when_no_chat_run_is_in_progress()
    {
        await _chatService.ReportChatActivityAsync(_agentId, Guid.NewGuid(), AgentActivityState.Chatting, "hello");
        await _chatService.ReportChatActivityAsync(_agentId, Guid.NewGuid(), AgentActivityState.Idle);

        await _chatService.ReportAgentActivityAsync(CreateHeartbeat(AgentActivityState.Listening));

        _activityRegistry.Get(_agentId).ShouldNotBeNull().State.ShouldBe(AgentActivityState.Listening);
    }

    [Fact]
    public async Task A_heartbeat_should_report_the_agent_when_the_chat_run_ended_without_reporting_it()
    {
        await _chatService.ReportChatActivityAsync(_agentId, Guid.NewGuid(), AgentActivityState.Chatting, "hello");
        _historyService.HasOpenRunAsync(Arg.Any<Guid>(), _agentId).Returns(false);

        await _chatService.ReportAgentActivityAsync(CreateHeartbeat(AgentActivityState.Listening));

        _activityRegistry.Get(_agentId).ShouldNotBeNull().State.ShouldBe(AgentActivityState.Listening);
    }

    [Fact]
    public async Task The_run_that_reported_chatting_should_clear_it_when_it_finishes()
    {
        var sessionId = Guid.NewGuid();
        await _chatService.ReportChatActivityAsync(_agentId, sessionId, AgentActivityState.Chatting, "hello");

        await _chatService.ReportChatActivityAsync(_agentId, sessionId, AgentActivityState.Idle);

        _activityRegistry.Get(_agentId).ShouldNotBeNull().State.ShouldBe(AgentActivityState.Idle);
    }

    [Fact]
    public void A_stale_activity_should_expire_and_report_idle()
    {
        _activityRegistry.Report(
            new AgentActivityDto
            {
                AgentId = _agentId,
                State = AgentActivityState.Chatting,
                LastSeenUtc = DateTime.UtcNow.AddSeconds(-100)
            }
        );
        var updates = new List<AgentActivityDto>();
        _activityRegistry.Updated += updates.Add;

        _activityRegistry.Get(_agentId).ShouldBeNull();

        updates.ShouldHaveSingleItem().State.ShouldBe(AgentActivityState.Idle);
    }

    [Fact]
    public void Removing_an_activity_should_report_idle()
    {
        _activityRegistry.Report(new AgentActivityDto { AgentId = _agentId, State = AgentActivityState.Chatting });
        var updates = new List<AgentActivityDto>();
        _activityRegistry.Updated += updates.Add;

        _activityRegistry.Remove(_agentId);

        updates.ShouldHaveSingleItem().State.ShouldBe(AgentActivityState.Idle);
        _activityRegistry.Get(_agentId).ShouldBeNull();
    }

    private AgentActivityDto CreateHeartbeat(AgentActivityState state) =>
        new()
        {
            AgentId = _agentId,
            State = state,
            Title = "Waiting for dispatched steps"
        };
}