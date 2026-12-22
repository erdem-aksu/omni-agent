using System;
using System.Collections.Generic;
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
    public async Task Scheduler_should_queue_the_other_due_automations_when_one_cannot_start()
    {
        var agents = await CreateAgentsAsync(1);
        var dueTime = DateTime.UtcNow.AddMinutes(-1);
        var interval = new DateTimeExpression(TimeSpan.FromMinutes(5));
        var first = await CreateAutomationAsync(agents[0].Id, dueTime, interval, Step(1));
        var failing = await CreateAutomationAsync(agents[0].Id, dueTime, interval);
        var last = await CreateAutomationAsync(agents[0].Id, dueTime, interval, Step(1));

        await RunSchedulerAsync();

        (await GetRunsForAutomationAsync(first.Id)).ShouldHaveSingleItem();
        (await GetRunsForAutomationAsync(failing.Id)).ShouldBeEmpty();
        (await GetRunsForAutomationAsync(last.Id)).ShouldHaveSingleItem();

        var storedFailing = await WithUnitOfWorkAsync(() => Automations.GetAsync(failing.Id));

        storedFailing.LastExecution.ShouldNotBeNull();
        storedFailing.NextExecution.ShouldNotBeNull();
        storedFailing.NextExecution.Value.ShouldBeGreaterThan(DateTime.UtcNow);
    }

    [Fact]
    public async Task Starter_should_start_many_runs_and_report_each_input_in_order()
    {
        var agents = await CreateAgentsAsync(1);
        var ok = await CreateAutomationAsync(agents[0].Id, null, null, Step(1));
        var noSteps = await CreateAutomationAsync(agents[0].Id);

        var results = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>()
                .TryStartManyAsync(
                    [
                        new AutomationRunStartInput { Automation = noSteps, TriggerType = AutomationType.Manual },
                        new AutomationRunStartInput { Automation = ok, TriggerType = AutomationType.Manual }
                    ]
                )
        );

        results.Count.ShouldBe(2);
        results[0].Run.ShouldBeNull();
        results[0].FailureReason.ShouldBe(AutomationRunStartFailureReason.NoSteps);
        results[1].Run.ShouldNotBeNull();
        (await GetRunsForAutomationAsync(ok.Id)).ShouldHaveSingleItem();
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
    public async Task Scheduler_should_queue_more_due_automations_than_one_batch_holds()
    {
        const int automationCount = AutomationRunLimits.SchedulerBatchSize + 100;

        await CreateDueAutomationsAsync(await CreateAgentsAsync(2), automationCount);

        await RunSchedulerAsync();

        // A tick stops at its time budget, so a loaded machine needs another one for the second batch.
        await RunSchedulerAsync();

        (await CountRunsAsync()).ShouldBe(automationCount);
    }

    [Fact]
    public async Task Scheduled_runs_should_be_dispatched_within_agent_capacity()
    {
        const int automationCount = 100;
        const int agentCount = 2;
        const int capacity = 20;

        var agents = await CreateAgentsAsync(agentCount);

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<ISettingManager>()
                .SetGlobalAsync(OmniAgentSettings.Agent.MaxConcurrentAutomations, capacity.ToString())
        );

        await CreateDueAutomationsAsync(agents, automationCount);
        await RunSchedulerAsync();

        var loop = CreateLoop();

        for (var iteration = 0; iteration < 500 && await CountPendingStepsAsync() > 0; iteration++)
        {
            await WithUnitOfWorkAsync(() => loop.DispatchOnceAsync());
        }

        Dispatcher.Dispatched.Count.ShouldBe(automationCount);
        Dispatcher.MaxConcurrent.ShouldBeLessThanOrEqualTo(agentCount * capacity);
        (await CountPendingStepsAsync()).ShouldBe(0);
    }

    private async Task<int> CountRunsAsync() =>
        await WithUnitOfWorkAsync(async () => await Runs.AsyncExecuter.CountAsync(await Runs.GetQueryableAsync()));

    private Task CreateDueAutomationsAsync(List<Agent> agents, int automationCount)
    {
        var dueTime = DateTime.UtcNow.AddMinutes(-1);

        return WithUnitOfWorkAsync(async () =>
            {
                var automations = Enumerable.Range(0, automationCount)
                    .Select(
                        index =>
                        {
                            var step = Step(1);
                            step.TargetAgentId = agents[index % agents.Count].Id;

                            return new Automation
                            {
                                UserId = agents[index % agents.Count].UserId,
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
    }
}