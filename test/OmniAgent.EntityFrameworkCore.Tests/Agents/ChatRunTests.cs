using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Chats;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

public class ChatRunTests : AutomationRunTestBase
{
    [Fact]
    public async Task A_chat_message_should_start_a_run_without_an_automation()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();

        var run = await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, sessionId));

        run.ShouldNotBeNull();
        run.AutomationId.ShouldBeNull();
        run.ChatSessionId.ShouldBe(sessionId);
        run.OwnerUserId.ShouldBe(CurrentUserId);
        run.TriggerEventName.ShouldBe("ChatMessageReceived");
        run.TriggerEventData["SessionId"].ShouldBe(sessionId.ToString());

        var step = run.Steps.ShouldHaveSingleItem();
        step.TargetAgentId.ShouldBe(agents[0].Id);
        step.Status.ShouldBe(AutomationStepStatus.Pending);
    }

    [Fact]
    public async Task The_target_access_check_should_work_outside_a_unit_of_work()
    {
        var agents = await CreateAgentsAsync(1);

        await ServiceProvider.GetRequiredService<IAutomationTargetAccessChecker>()
            .CheckAsync(CurrentUserId, [agents[0].Id]);
    }

    [Fact]
    public async Task A_chat_run_should_dispatch_its_step_without_an_automation()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();

        var run = await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, sessionId));

        await DispatchOnceAsync();

        var dispatched = Dispatcher.Dispatched.ShouldHaveSingleItem();
        dispatched.TargetAgentId.ShouldBe(agents[0].Id);
        dispatched.AutomationId.ShouldBeNull();
        dispatched.ChatSessionId.ShouldBe(sessionId);

        var stored = await WithUnitOfWorkAsync(() => Runs.GetAsync(run!.Id));
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task A_long_chat_message_and_attachment_should_reach_the_run_in_full()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();
        var message = new string('m', 10_000);
        var attachment = "data:image/png;base64," + new string('A', 10_000);
        var input = CreateChatInput(agents[0].Id, sessionId);
        input.EventData["MessageText"] = message;
        input.EventData["AttachmentData"] = attachment;
        input.EventData["AttachmentName"] = "picture.png";
        input.EventData["AttachmentContentType"] = "Image";

        var run = await ServiceProvider.GetRequiredService<IAutomationRunStarter>().StartChatAsync(input);

        run.ShouldNotBeNull();
        run.TriggerEventData["MessageText"].ShouldBe(message);
        run.TriggerEventData["AttachmentData"].ShouldBe(attachment);

        await DispatchOnceAsync();

        var dispatched = Dispatcher.Dispatched.ShouldHaveSingleItem();
        dispatched.TriggerEventData["MessageText"].ShouldBe(message);
        dispatched.TriggerEventData["AttachmentData"].ShouldBe(attachment);
    }

    [Fact]
    public async Task Cancelling_a_chat_session_should_cancel_only_the_calling_agents_runs()
    {
        var agents = await CreateAgentsAsync(2);
        var sessionId = Guid.NewGuid();
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        var run = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        var otherRun = await starter.StartChatAsync(CreateChatInput(agents[1].Id, sessionId));

        await CreateCanceller().CancelChatSessionRunsAsync(sessionId, agents[0].Id);

        (await GetRunAsync(run!.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
        (await GetRunAsync(otherRun!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);
    }

    [Fact]
    public async Task A_second_message_in_a_session_should_run_after_the_first()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        var first = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        var second = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));

        await DispatchOnceAsync();

        (await GetRunAsync(first!.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
        (await GetRunAsync(second!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);

        await DispatchOnceAsync();

        (await GetRunAsync(second.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task Messages_to_other_agents_or_sessions_should_not_wait_for_each_other()
    {
        var agents = await CreateAgentsAsync(2);
        var sessionId = Guid.NewGuid();
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        await starter.StartChatAsync(CreateChatInput(agents[1].Id, sessionId));
        await starter.StartChatAsync(CreateChatInput(agents[0].Id, Guid.NewGuid()));

        await DispatchOnceAsync();

        Dispatcher.Dispatched.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Cancelling_a_chat_session_should_cancel_the_queued_messages_too()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        var first = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        var second = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));

        Dispatcher.Handler = async _ =>
        {
            await CreateCanceller().CancelChatSessionRunsAsync(sessionId, agents[0].Id);

            return Failed();
        };

        await DispatchOnceAsync();
        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem();
        (await GetRunAsync(first!.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
        (await GetRunAsync(second!.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_chat_run_should_be_reported_to_its_session(bool expired)
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();
        var run = await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        var chatEvents = new List<AgentChatEventEto>();

        Dispatcher.Handler = _ => Task.FromResult(Failed());

        if (expired)
        {
            await SetRunAsync(run!.Id, x => x.DeadlineUtc = DateTime.UtcNow.AddMinutes(-1));
        }

        using (ServiceProvider.GetRequiredService<IDistributedEventBus>().Subscribe<AgentChatEventEto>(
                   chatEvent =>
                   {
                       chatEvents.Add(chatEvent);

                       return Task.CompletedTask;
                   }
               ))
        {
            await DispatchOnceAsync();
        }

        var reported = chatEvents.ShouldHaveSingleItem();
        reported.Type.ShouldBe(AgentChatEventType.ChatResponse);
        reported.AgentId.ShouldBe(agents[0].Id);
        reported.SessionId.ShouldBe(sessionId.ToString());
        reported.Content.ShouldBe(ChatMessageKeys.RunStartFailed);
    }

    [Fact]
    public async Task Ending_the_chat_runs_of_an_agent_should_leave_its_automations_and_other_agents_alone()
    {
        var agents = await CreateAgentsAsync(2);
        var sessionId = Guid.NewGuid();
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        var run = await starter.StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        var otherRun = await starter.StartChatAsync(CreateChatInput(agents[1].Id, sessionId));
        var automationRun = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));
        var chatEvents = new List<AgentChatEventEto>();

        using (ServiceProvider.GetRequiredService<IDistributedEventBus>().Subscribe<AgentChatEventEto>(
                   chatEvent =>
                   {
                       chatEvents.Add(chatEvent);

                       return Task.CompletedTask;
                   }
               ))
        {
            await CreateCanceller().CancelAgentChatRunsAsync(agents[0].Id);
        }

        (await GetRunAsync(run!.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
        (await GetRunAsync(otherRun!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);
        (await GetRunAsync(automationRun!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);

        var reported = chatEvents.ShouldHaveSingleItem();
        reported.Type.ShouldBe(AgentChatEventType.ChatResponse);
        reported.AgentId.ShouldBe(agents[0].Id);
        reported.SessionId.ShouldBe(sessionId.ToString());
        reported.Content.ShouldBe(ChatMessageKeys.AgentNotReconnected);
    }

    [Fact]
    public async Task A_chat_message_should_run_while_the_automation_capacity_is_used_up()
    {
        var agents = await CreateAgentsAsync(1);
        var sessionId = Guid.NewGuid();
        await SetCapacityAsync(1);
        var occupying = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));
        await SetStepDispatchedAsync(occupying!.Steps.Single().Id);
        var waiting = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));

        await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, sessionId));
        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem().ChatSessionId.ShouldBe(sessionId);
        (await GetRunAsync(waiting!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);
    }

    [Fact]
    public async Task A_chat_run_in_flight_should_not_use_up_the_automation_capacity()
    {
        var agents = await CreateAgentsAsync(1);
        await SetCapacityAsync(1);
        var chat = await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, Guid.NewGuid()));
        await SetStepDispatchedAsync(chat!.Steps.Single().Id);
        await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));

        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem().ChatSessionId.ShouldBeNull();
    }

    [Fact]
    public async Task A_backlog_of_automation_steps_should_not_push_a_chat_message_out_of_the_batch()
    {
        var agents = await CreateAgentsAsync(1);

        for (var index = 0; index < AutomationRunLimits.DispatchBatchSize; index++)
        {
            await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));
        }

        var sessionId = Guid.NewGuid();
        await ServiceProvider.GetRequiredService<IAutomationRunStarter>()
            .StartChatAsync(CreateChatInput(agents[0].Id, sessionId));

        await DispatchOnceAsync();

        Dispatcher.Dispatched.Select(x => x.ChatSessionId).ShouldContain(sessionId);
    }

    private Task SetCapacityAsync(int capacity) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<ISettingManager>()
                .SetGlobalAsync(OmniAgentSettings.Agent.MaxConcurrentAutomations, capacity.ToString())
        );

    private Task SetStepDispatchedAsync(Guid stepId) =>
        SetStepAsync(
            stepId,
            x =>
            {
                x.Status = AutomationStepStatus.Dispatched;
                x.StartTime = DateTime.UtcNow;
                x.NextAttemptTime = DateTime.UtcNow.AddMinutes(5);
            }
        );

    private static ChatRunStartInput CreateChatInput(Guid agentId, Guid sessionId) =>
        new()
        {
            AgentId = agentId,
            OwnerUserId = CurrentUserId,
            ChatSessionId = sessionId,
            EventData = new Dictionary<string, string?>
            {
                ["SessionId"] = sessionId.ToString(),
                ["MessageText"] = "hello"
            }
        };
}