using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Sharing;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationEventDispatcherTests : AutomationRunTestBase
{
    [Fact]
    public async Task Event_should_start_a_run_for_a_matching_automation_of_the_agent_owner()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateEventAutomationAsync(agents[0].Id, CurrentUserId, "FileChanged");

        var runs = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "FileChanged",
                new Dictionary<string, string?> { ["Path"] = "invoice.pdf" },
                includeAllUserAgents: false
            )
        );

        var run = runs.ShouldHaveSingleItem();
        run.AutomationId.ShouldBe(automation.Id);
        run.TriggerType.ShouldBe(AutomationType.EventTriggered);
        run.TriggerEventName.ShouldBe("FileChanged");
        run.TriggerEventData.ShouldBe(new Dictionary<string, string?> { ["Path"] = "invoice.pdf" });
        run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(agents[0].Id);
    }

    [Fact]
    public async Task Event_should_not_start_a_run_for_another_event_or_an_inactive_automation()
    {
        var agents = await CreateAgentsAsync(1);
        await CreateEventAutomationAsync(agents[0].Id, CurrentUserId, "FileChanged");
        await CreateEventAutomationAsync(agents[0].Id, CurrentUserId, "EmailReceived", isActive: false);

        var runs = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "EmailReceived",
                [],
                includeAllUserAgents: false
            )
        );

        runs.ShouldBeEmpty();
    }

    [Fact]
    public async Task Event_should_match_a_users_other_agents_only_when_all_user_agents_are_included()
    {
        var agents = await CreateAgentsAsync(2);
        var automation = await CreateEventAutomationAsync(agents[1].Id, CurrentUserId, "Custom");

        var direct = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "Custom",
                [],
                includeAllUserAgents: false
            )
        );

        direct.ShouldBeEmpty();

        var published = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "Custom",
                [],
                includeAllUserAgents: true
            )
        );

        published.ShouldHaveSingleItem().AutomationId.ShouldBe(automation.Id);
    }

    [Fact]
    public async Task Event_should_match_an_automation_of_another_owner_that_targets_the_triggering_agent()
    {
        var agents = await CreateAgentsAsync(1);
        var otherUserId = Guid.NewGuid();
        await CreateUserAndShareAgentAsync(otherUserId, agents[0].Id);
        var automation = await CreateEventAutomationAsync(agents[0].Id, otherUserId, "WebhookReceived");

        var runs = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "WebhookReceived",
                [],
                includeAllUserAgents: false
            )
        );

        runs.ShouldHaveSingleItem().AutomationId.ShouldBe(automation.Id);
    }

    private Task CreateUserAndShareAgentAsync(Guid userId, Guid agentId) =>
        WithUnitOfWorkAsync(async () =>
        {
            await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
                .InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);

            await ServiceProvider.GetRequiredService<IRepository<ResourceShare, Guid>>()
                .InsertAsync(
                    new ResourceShare(Guid.NewGuid())
                    {
                        ResourceType = ResourceType.Agent,
                        ResourceId = agentId,
                        GranteeType = GranteeType.User,
                        GranteeId = userId,
                        Capabilities = ResourceCapability.Run
                    },
                    autoSave: true
                );
        });

    [Fact]
    public async Task Event_should_link_the_parent_run_and_skip_an_automation_without_steps()
    {
        var agents = await CreateAgentsAsync(1);
        var parent = await QueueRunAsync(Step(1));
        await CreateEventAutomationAsync(agents[0].Id, CurrentUserId, "NoSteps", withSteps: false);
        var automation = await CreateEventAutomationAsync(agents[0].Id, CurrentUserId, "FileChanged");

        var runs = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<AutomationEventDispatcher>().StartAsync(
                agents[0].Id,
                CurrentUserId,
                "FileChanged",
                [],
                includeAllUserAgents: false,
                parentRunId: parent.Id
            )
        );

        var run = runs.ShouldHaveSingleItem();
        run.AutomationId.ShouldBe(automation.Id);
        run.ParentRunId.ShouldBe(parent.Id);
    }

    private Task<Automation> CreateEventAutomationAsync(
        Guid targetAgentId,
        Guid ownerUserId,
        string eventName,
        bool isActive = true,
        bool withSteps = true) =>
        WithUnitOfWorkAsync(async () =>
        {
            var automation = new Automation
            {
                UserId = ownerUserId,
                Name = $"automation-{Guid.NewGuid():N}",
                Description = "Listens for an event.",
                Type = AutomationType.EventTriggered,
                TriggerEventName = eventName,
                IsActive = isActive,
                Steps = withSteps
                    ?
                    [
                        new AutomationStep
                        {
                            Order = 1,
                            Name = "Step 1",
                            Action = "Local-Echo",
                            ExecutionType = AutomationStepExecutionType.Direct,
                            TargetAgentId = targetAgentId
                        }
                    ]
                    : []
            };

            await Automations.InsertAsync(automation, autoSave: true);

            return automation;
        });
}