using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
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