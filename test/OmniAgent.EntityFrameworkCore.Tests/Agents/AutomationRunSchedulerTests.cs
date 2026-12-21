using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Clock;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunSchedulerTests : AutomationRunTestBase
{
    [Fact]
    public async Task Scheduler_should_create_a_run_for_a_user_owned_automation_with_the_step_target()
    {
        var agents = await CreateAgentsAsync(1);
        var step = Step(1);
        step.TargetAgentId = agents[0].Id;
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            DateTime.UtcNow.AddMinutes(-1),
            new DateTimeExpression(TimeSpan.FromMinutes(5)),
            step
        );

        automation.UserId.ShouldBe(CurrentUserId);

        await RunSchedulerAsync();

        var run = await GetRunForAutomationAsync(automation.Id);
        run.OwnerUserId.ShouldBe(CurrentUserId);
        run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(agents[0].Id);
        run.Steps.Single().TargetAgentName.ShouldBe(agents[0].Name);
    }

    [Fact]
    public async Task Scheduler_should_skip_an_automation_without_steps()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            DateTime.UtcNow.AddMinutes(-1),
            new DateTimeExpression(TimeSpan.FromMinutes(5))
        );

        await RunSchedulerAsync();

        (await GetRunsForAutomationAsync(automation.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Scheduler_should_compensate_a_missed_run_once_and_resume_the_cadence()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            DateTime.UtcNow.AddHours(-3),
            new DateTimeExpression(TimeSpan.FromMinutes(5)),
            Step(1),
            Step(2)
        );

        await RunSchedulerAsync();

        var storedAutomation = await WithUnitOfWorkAsync(() => Automations.GetAsync(automation.Id));
        var runs = await GetRunsForAutomationAsync(automation.Id);

        runs.Count.ShouldBe(1);
        storedAutomation.LastExecution.ShouldNotBeNull();
        storedAutomation.NextExecution.ShouldNotBeNull();
        storedAutomation.NextExecution.Value.ShouldBeGreaterThan(DateTime.UtcNow);

        var run = runs.Single();
        run.Status.ShouldBe(AutomationRunStatus.Pending);
        run.Steps.Single(x => x.Order == 1).NextAttemptTime.ShouldNotBeNull();
        run.Steps.Single(x => x.Order == 2).NextAttemptTime.ShouldBe(DateTime.MaxValue);

        await RunSchedulerAsync();

        (await GetRunsForAutomationAsync(automation.Id)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Scheduler_should_keep_the_interval_cadence_anchored_after_a_backlog()
    {
        var agents = await CreateAgentsAsync(1);
        var interval = TimeSpan.FromMinutes(5);
        var scheduled = DateTime.UtcNow.AddMinutes(-7.5);
        var automation = await CreateAutomationAsync(agents[0].Id, scheduled, new DateTimeExpression(interval), Step(1));

        await RunSchedulerAsync();

        var storedAutomation = await WithUnitOfWorkAsync(() => Automations.GetAsync(automation.Id));

        storedAutomation.NextExecution.ShouldNotBeNull();
        storedAutomation.NextExecution.Value.ShouldBeGreaterThan(DateTime.UtcNow);
        storedAutomation.NextExecution.Value.ShouldBeLessThanOrEqualTo(DateTime.UtcNow.Add(interval));
        ((storedAutomation.NextExecution.Value - scheduled).Ticks % interval.Ticks).ShouldBe(0);
    }

    [Fact]
    public async Task Scheduler_should_queue_many_due_automations_and_dispatch_them_within_agent_capacity()
    {
        const int automationCount = 1000;
        const int agentCount = 2;
        const int capacity = 20;

        var agents = await CreateAgentsAsync(agentCount);

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<ISettingManager>()
                .SetGlobalAsync(OmniAgentSettings.Agent.MaxConcurrentAutomations, capacity.ToString())
        );

        var dueTime = DateTime.UtcNow.AddMinutes(-1);

        await WithUnitOfWorkAsync(async () =>
            {
                var automations = Enumerable.Range(0, automationCount)
                    .Select(
                        index =>
                        {
                            var step = Step(1);
                            step.TargetAgentId = agents[index % agentCount].Id;

                            return new Automation
                            {
                                UserId = agents[index % agentCount].UserId,
                                Name = $"automation-{index}",
                                Description = "Bulk.",
                                Type = AutomationType.Scheduled,
                                IsActive = true,
                                NextExecution = dueTime,
                                Interval = new DateTimeExpression(TimeSpan.FromMinutes(5)),
                                Steps = [step],
                                Timeout = TimeSpan.FromHours(1)
                            };
                        }
                    )
                    .ToList();

                await Automations.InsertManyAsync(automations, autoSave: true);
            }
        );

        await RunSchedulerAsync();

        (await WithUnitOfWorkAsync(async () => await Runs.AsyncExecuter.CountAsync(await Runs.GetQueryableAsync()))).ShouldBe(automationCount);

        var loop = CreateLoop();

        for (var iteration = 0; iteration < 500 && await CountPendingStepsAsync() > 0; iteration++)
        {
            await WithUnitOfWorkAsync(() => loop.DispatchOnceAsync());
        }

        Dispatcher.Dispatched.Count.ShouldBe(automationCount);
        Dispatcher.MaxConcurrent.ShouldBeLessThanOrEqualTo(agentCount * capacity);
        (await CountPendingStepsAsync()).ShouldBe(0);
    }
}