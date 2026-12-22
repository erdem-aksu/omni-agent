using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using NSubstitute;
using OmniAgent.BackgroundJobs;
using OmniAgent.Clock;
using OmniAgent.Emailing;
using OmniAgent.Emailing.Models;
using OmniAgent.Localization;
using OmniAgent.Sharing;
using Shouldly;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.TextTemplating;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunDispatchTests : AutomationRunTestBase
{
    private static readonly FakeJobManager JobManager = new();

    public AutomationRunDispatchTests() => JobManager.Reset();

    // The test base allows everything; this class needs the real permission checks for the share test.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Singleton<IHangfireJobManager>(JobManager));
    }

    [Fact]
    public async Task Dispatch_should_complete_a_step_and_release_the_next_one()
    {
        var run = await QueueRunAsync(Step(1), Step(2));

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(1);

        var stored = await GetRunAsync(run.Id);
        var first = stored.Steps.Single(x => x.Order == 1);
        var second = stored.Steps.Single(x => x.Order == 2);

        first.Status.ShouldBe(AutomationStepStatus.Completed);
        first.Result.ShouldBe("done");
        second.Status.ShouldBe(AutomationStepStatus.Pending);
        second.NextAttemptTime.ShouldNotBeNull();
        second.NextAttemptTime.Value.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
        stored.Status.ShouldBe(AutomationRunStatus.Running);
    }

    [Fact]
    public async Task Dispatch_should_complete_the_run_after_the_last_step()
    {
        var run = await QueueRunAsync(Step(1));

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);

        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.EndTime.ShouldNotBeNull();
        stored.Duration.ShouldNotBeNull();
    }

    [Fact]
    public async Task Dispatch_should_claim_a_step_only_once()
    {
        var run = await QueueRunAsync(Step(1));

        var first = await DispatchOnceAsync();
        var second = await DispatchOnceAsync();

        first.ShouldBe(1);
        second.ShouldBe(0);
        Dispatcher.Dispatched.Count.ShouldBe(1);
        (await GetRunAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task Dispatch_should_not_claim_a_step_that_is_already_dispatched()
    {
        var run = await QueueRunAsync(Step(1));
        var step = run.Steps.Single();

        await SetStepAsync(
            step.Id,
            x =>
            {
                x.Status = AutomationStepStatus.Dispatched;
                x.StartTime = DateTime.UtcNow;
                x.NextAttemptTime = DateTime.UtcNow.AddMinutes(5);
            }
        );

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(0);
        Dispatcher.Dispatched.ShouldBeEmpty();
    }

    [Fact]
    public async Task Dispatch_should_resume_a_step_whose_lease_expired()
    {
        var run = await QueueRunAsync(Step(1));
        var step = run.Steps.Single();

        await SetStepAsync(
            step.Id,
            x =>
            {
                x.Status = AutomationStepStatus.Dispatched;
                x.AttemptCount = 1;
                x.StartTime = DateTime.UtcNow.AddMinutes(-30);
                x.NextAttemptTime = DateTime.UtcNow.AddMinutes(-1);
            }
        );

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(1);
        Dispatcher.Dispatched.ShouldHaveSingleItem().RunId.ShouldBe(step.AgentRunId);
        (await GetRunAsync(run.Id)).Steps.Single().Status.ShouldBe(AutomationStepStatus.Completed);
    }

    [Fact]
    public async Task A_late_result_of_a_superseded_attempt_should_be_ignored()
    {
        var run = await QueueRunAsync(Step(1));
        var step = run.Steps.Single();

        Dispatcher.Handler = async _ =>
        {
            await SetStepAsync(step.Id, x => x.AttemptCount++);

            return Failed();
        };

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Running);
        stored.Steps.Single().Status.ShouldBe(AutomationStepStatus.Dispatched);
    }

    [Fact]
    public async Task A_result_should_be_applied_after_the_run_state_lock_timed_out()
    {
        var run = await QueueRunAsync(Step(1));
        var handle = Substitute.For<IAbpDistributedLockHandle>();
        var distributedLock = Substitute.For<IAbpDistributedLock>();
        distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle, null, handle);
        var loop = ActivatorUtilities.CreateInstance<AutomationDispatchLoop>(ServiceProvider, Dispatcher, distributedLock);

        await WithUnitOfWorkAsync(() => loop.DispatchOnceAsync());

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.Steps.Single().Result.ShouldBe("done");
        Dispatcher.Dispatched.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_result_should_be_applied_after_a_transient_error()
    {
        var run = await QueueRunAsync(Step(1));
        var handle = Substitute.For<IAbpDistributedLockHandle>();
        var distributedLock = Substitute.For<IAbpDistributedLock>();
        distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ => handle, _ => throw new InvalidOperationException("connection lost"), _ => handle);
        var loop = ActivatorUtilities.CreateInstance<AutomationDispatchLoop>(ServiceProvider, Dispatcher, distributedLock);

        await WithUnitOfWorkAsync(() => loop.DispatchOnceAsync());

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.Steps.Single().Result.ShouldBe("done");
        Dispatcher.Dispatched.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_result_should_be_applied_once_when_the_error_follows_the_commit()
    {
        var run = await QueueRunAsync(Step(1), Step(2));
        var handle = Substitute.For<IAbpDistributedLockHandle>();
        var failingHandle = Substitute.For<IAbpDistributedLockHandle>();
        failingHandle.DisposeAsync().Returns(_ => throw new InvalidOperationException("connection lost"));
        var distributedLock = Substitute.For<IAbpDistributedLock>();
        distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle, failingHandle, handle);
        var loop = ActivatorUtilities.CreateInstance<AutomationDispatchLoop>(ServiceProvider, Dispatcher, distributedLock);

        await WithUnitOfWorkAsync(() => loop.DispatchOnceAsync());

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Running);
        stored.Steps.Single(x => x.Order == 1).Status.ShouldBe(AutomationStepStatus.Completed);
        stored.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Pending);
    }

    [Theory]
    [InlineData(0, null, 60)]
    [InlineData(2, null, 186)]
    [InlineData(2, 3, 366)]
    public async Task Dispatch_timeout_should_cover_every_retry_and_goal_round(int maxRetries, int? maxGoalRounds, int expectedSeconds)
    {
        var agents = await CreateAgentsAsync(1);
        var step = Step(1);
        step.TimeoutSeconds = 60;
        step.GoalCondition = maxGoalRounds == null ? null : "true";
        step.MaxGoalRounds = maxGoalRounds;
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, step);
        automation.MaxRetries = maxRetries;
        await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));
        await StartRunAsync(automation);

        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem().TimeoutSeconds.ShouldBe(expectedSeconds);
    }

    [Fact]
    public async Task Dispatch_timeout_should_not_exceed_the_run_deadline()
    {
        var step = Step(1);
        step.TimeoutSeconds = 60;
        var run = await QueueRunAsync(step);
        await SetRunAsync(run.Id, x => x.DeadlineUtc = DateTime.UtcNow.AddSeconds(30));

        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem().TimeoutSeconds.ShouldBeLessThanOrEqualTo(30);
    }

    [Fact]
    public async Task Offline_target_should_retry_with_increasing_backoff()
    {
        var run = await QueueRunAsync(Step(1));
        Dispatcher.Handler = _ => Task.FromResult(AutomationStepDispatchResult.TargetOffline());
        var expectedDelays = new[] { 5, 10, 30, 60, 60 };

        foreach (var expectedDelay in expectedDelays)
        {
            var before = DateTime.UtcNow;

            await DispatchOnceAsync();

            var stored = await GetRunAsync(run.Id);
            var step = stored.Steps.Single();

            step.Status.ShouldBe(AutomationStepStatus.Pending);
            step.NextAttemptTime.ShouldNotBeNull();
            (step.NextAttemptTime.Value - before).TotalSeconds.ShouldBe(expectedDelay, 1);
            stored.Status.ShouldBe(AutomationRunStatus.Waiting);

            await SetStepAsync(step.Id, x => x.NextAttemptTime = DateTime.UtcNow.AddSeconds(-1));
        }
    }

    [Fact]
    public async Task Offline_target_should_fail_the_run_after_the_automation_timeout()
    {
        var run = await QueueRunAsync(Step(1));
        var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();

        Dispatcher.Handler = async input =>
        {
            await SetRunAsync(run.Id, x => x.DeadlineUtc = DateTime.UtcNow.AddSeconds(-1));

            return AutomationStepDispatchResult.TargetOffline();
        };

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        var step = stored.Steps.Single();

        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldBe(localizer["AutomationTargetAgentOffline", step.TargetAgentName!].Value);
        step.Status.ShouldBe(AutomationStepStatus.Failed);
    }

    [Fact]
    public async Task Dispatch_should_fail_a_run_that_is_past_its_deadline()
    {
        var run = await QueueRunAsync(Step(1));

        await SetRunAsync(run.Id, x => x.DeadlineUtc = DateTime.UtcNow.AddMinutes(-1));

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(0);

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNull();
        stored.Steps.Single().Status.ShouldBe(AutomationStepStatus.Cancelled);
    }

    [Fact]
    public async Task Cancel_should_propagate_to_child_runs_and_agent_runs()
    {
        var run = await QueueRunAsync(Step(1), Step(2));
        var step = run.Steps.Single(x => x.Order == 1);
        var agents = await CreateAgentsAsync(1);
        var childAutomation = await CreateAutomationAsync(agents[0].Id, DateTime.UtcNow.AddMinutes(-1), new DateTimeExpression(TimeSpan.FromMinutes(5)), Step(1));
        await RunSchedulerAsync();
        var child = await GetRunForAutomationAsync(childAutomation.Id);
        await SetRunAsync(child.Id, x => x.ParentRunId = run.Id);
        await SetStepAsync(
            step.Id,
            x =>
            {
                x.Status = AutomationStepStatus.Running;
                x.StartTime = DateTime.UtcNow;
            }
        );

        await CancelRunAsync(run.Id);

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Cancelled);
        stored.Steps.ShouldAllBe(x => x.Status == AutomationStepStatus.Cancelled);
        (await GetRunAsync(child.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
        Dispatcher.Cancelled.ShouldContain((step.TargetAgentId!.Value, step.AgentRunId));
    }

    [Fact]
    public async Task Cancelling_a_run_should_mark_its_manual_automation_cancelled()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, Step(1), Step(2));

        var run = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>().StartAsync(
                new AutomationRunStartInput
                {
                    Automation = automation,
                    TriggerType = AutomationType.Manual,
                    CommitImmediately = false
                }
            )
        );

        await CancelRunAsync(run!.Id);

        var stored = await WithUnitOfWorkAsync(() => Automations.GetAsync(automation.Id));
        stored.Status.ShouldBe(AutomationStatus.Cancelled);
    }

    [Fact]
    public async Task Stop_policy_should_fail_the_run_and_cancel_remaining_steps()
    {
        var run = await QueueRunAsync(Step(1), Step(2));
        Dispatcher.Handler = _ => Task.FromResult(Failed());

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldBe("boom");
        stored.Steps.Single(x => x.Order == 1).Status.ShouldBe(AutomationStepStatus.Failed);
        stored.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Cancelled);
    }

    [Fact]
    public async Task Continue_policy_should_release_the_next_step()
    {
        var run = await QueueRunAsync(Step(1, AutomationStepErrorPolicy.Continue), Step(2));
        Dispatcher.Handler = input => Task.FromResult(
            input.Step.Order == 1 ? Failed() : Completed("second")
        );

        await DispatchOnceAsync();

        var afterFailure = await GetRunAsync(run.Id);
        afterFailure.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Pending);

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Completed);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
    }

    [Fact]
    public async Task Compensate_policy_should_run_the_compensation_step_before_failing()
    {
        var run = await QueueRunAsync(
            Step(1, AutomationStepErrorPolicy.Compensate, compensateOrder: 3),
            Step(2),
            Step(3)
        );
        Dispatcher.Handler = input => Task.FromResult(
            input.Step.Order == 1 ? Failed() : Completed("compensated")
        );

        await DispatchOnceAsync();

        var afterFailure = await GetRunAsync(run.Id);
        var compensation = afterFailure.Steps.Single(x => x.Order == 3);

        afterFailure.Status.ShouldBe(AutomationRunStatus.Running);
        compensation.IsCompensation.ShouldBeTrue();
        compensation.Status.ShouldBe(AutomationStepStatus.Pending);
        compensation.NextAttemptTime.ShouldNotBeNull();

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldBe("boom");
        stored.Steps.Single(x => x.Order == 3).Status.ShouldBe(AutomationStepStatus.Completed);
    }

    [Fact]
    public async Task Dispatch_should_use_the_target_agent_of_each_step()
    {
        var agents = await CreateAgentsAsync(2);
        var first = Step(1);
        first.TargetAgentId = agents[0].Id;
        var second = Step(2);
        second.TargetAgentId = agents[1].Id;
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            DateTime.UtcNow.AddMinutes(-1),
            new DateTimeExpression(TimeSpan.FromMinutes(5)),
            first,
            second
        );

        await RunSchedulerAsync();

        var run = await GetRunForAutomationAsync(automation.Id);
        run.Steps.OrderBy(x => x.Order).Select(x => x.TargetAgentId).ShouldBe([agents[0].Id, agents[1].Id]);

        await DispatchOnceAsync();
        await DispatchOnceAsync();

        Dispatcher.Dispatched.Select(x => x.TargetAgentId).ShouldBe([agents[0].Id, agents[1].Id]);
    }

    [Fact]
    public async Task Dispatch_should_recheck_target_access_and_fail_the_run_when_the_share_is_revoked()
    {
        var target = await CreateAgentAsync(Guid.NewGuid());
        var shareRepository = ServiceProvider.GetRequiredService<IRepository<ResourceShare, Guid>>();
        var share = await WithUnitOfWorkAsync(
            () => shareRepository.InsertAsync(
                new ResourceShare(Guid.NewGuid())
                {
                    ResourceType = ResourceType.Agent,
                    ResourceId = target.Id,
                    GranteeType = GranteeType.User,
                    GranteeId = CurrentUserId,
                    Capabilities = ResourceCapability.Run
                },
                autoSave: true
            )
        );

        var step = Step(1);
        step.TargetAgentId = target.Id;
        var automation = await CreateAutomationAsync(
            target.Id,
            DateTime.UtcNow.AddMinutes(-1),
            new DateTimeExpression(TimeSpan.FromMinutes(5)),
            step
        );

        await RunSchedulerAsync();

        var run = await GetRunForAutomationAsync(automation.Id);

        await WithUnitOfWorkAsync(() => shareRepository.DeleteAsync(share));

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(0);
        Dispatcher.Dispatched.ShouldBeEmpty();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
        stored.Steps.Single().Status.ShouldBe(AutomationStepStatus.Failed);
    }

    [Fact]
    public async Task A_run_without_the_exempt_policy_should_wait_for_the_automation_capacity()
    {
        var agents = await CreateAgentsAsync(1);
        await SetCapacityAsync(1);
        var occupying = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));
        await SetStepDispatchedAsync(occupying!.Steps.Single().Id);
        var waiting = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));

        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldBeEmpty();
        (await GetRunAsync(waiting!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);
    }

    [Fact]
    public async Task A_run_with_the_exempt_policy_should_not_use_the_automation_capacity()
    {
        var agents = await CreateAgentsAsync(1);
        await SetCapacityAsync(1);
        var occupying = await StartRunAsync(await CreateAutomationAsync(agents[0].Id, null, null, Step(1)));
        await SetStepDispatchedAsync(occupying!.Steps.Single().Id);
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, Step(1));
        var exempt = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>().StartAsync(
                new AutomationRunStartInput
                {
                    Automation = automation,
                    TriggerType = AutomationType.Manual,
                    CapacityPolicy = RunCapacityPolicy.Exempt
                }
            )
        );

        await DispatchOnceAsync();

        var dispatched = Dispatcher.Dispatched.ShouldHaveSingleItem();
        dispatched.ParentRunId.ShouldBe(exempt!.Id);
        dispatched.ChatSessionId.ShouldBeNull();
        (await GetRunAsync(exempt.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task Runs_with_the_same_ordering_key_should_run_one_after_another()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, Step(1));
        var starter = ServiceProvider.GetRequiredService<IAutomationRunStarter>();
        var first = await WithUnitOfWorkAsync(
            () => starter.StartAsync(
                new AutomationRunStartInput { Automation = automation, TriggerType = AutomationType.Manual, OrderingKey = "lane" }
            )
        );
        var second = await WithUnitOfWorkAsync(
            () => starter.StartAsync(
                new AutomationRunStartInput { Automation = automation, TriggerType = AutomationType.Manual, OrderingKey = "lane" }
            )
        );

        await DispatchOnceAsync();

        (await GetRunAsync(first!.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
        (await GetRunAsync(second!.Id)).Status.ShouldBe(AutomationRunStatus.Pending);
    }

    [Fact]
    public async Task Parallel_mode_should_claim_independent_steps_together()
    {
        var agents = await CreateAgentsAsync(2);
        var first = Step(1);
        first.TargetAgentId = agents[0].Id;
        var second = Step(2);
        second.TargetAgentId = agents[1].Id;
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, first, second);

        automation.StepMode = StepExecutionMode.Parallel;
        await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));

        await StartRunAsync(automation);

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(2);
        Dispatcher.Dispatched.Select(x => x.Step.Order).OrderBy(x => x).ShouldBe([1, 2]);
    }

    [Fact]
    public async Task Parallel_mode_should_share_the_remaining_budget_between_steps()
    {
        var agents = await CreateAgentsAsync(2);
        var first = Step(1);
        first.TargetAgentId = agents[0].Id;
        var second = Step(2);
        second.TargetAgentId = agents[1].Id;
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, first, second);

        automation.StepMode = StepExecutionMode.Parallel;
        await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));

        var run = (await StartRunAsync(automation))!;

        await SetRunAsync(
            run.Id,
            x =>
            {
                x.MaxTokens = 10;
                x.MaxToolCalls = 5;
            }
        );

        await DispatchOnceAsync();

        Dispatcher.Dispatched.Count.ShouldBe(2);
        Dispatcher.Dispatched.Select(x => x.Automation.MaxTokens).OrderBy(x => x).ShouldBe(new long?[] { 5, 5 });
        Dispatcher.Dispatched.Select(x => x.Automation.MaxToolCalls).OrderBy(x => x).ShouldBe(new int?[] { 2, 3 });
    }

    [Fact]
    public async Task Parallel_mode_should_claim_a_dependent_step_only_after_its_dependency_completes()
    {
        var agents = await CreateAgentsAsync(1);
        var dependent = Step(2);
        dependent.Dependencies = [1];
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, Step(1), dependent);

        automation.StepMode = StepExecutionMode.Parallel;
        await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));

        var run = (await StartRunAsync(automation))!;

        await DispatchOnceAsync();

        Dispatcher.Dispatched.Select(x => x.Step.Order).ShouldBe([1]);

        await DispatchOnceAsync();

        Dispatcher.Dispatched.Select(x => x.Step.Order).ShouldBe([1, 2]);
        (await GetRunAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task Loop_should_repeat_its_body_until_the_until_condition_is_met()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            null,
            null,
            steps:
            [
                new AutomationStep
                {
                    Order = 1,
                    Name = "Loop",
                    LoopEndOrder = 3,
                    MaxIterations = 5,
                    UntilCondition = "StepResults.Step3.Result == \"stop\""
                },
                Step(2),
                Step(3)
            ]
        );
        var run = (await StartRunAsync(automation))!;
        var loopEndCalls = 0;

        Dispatcher.Handler = input =>
        {
            if (input.Step.Order != 3)
            {
                return Task.FromResult(Completed());
            }

            loopEndCalls++;
            var completed = loopEndCalls == 2;

            return Task.FromResult(Completed(completed ? "stop" : "again", loopCompleted: completed));
        };

        for (var iteration = 0; iteration < 10 && !(await GetRunAsync(run.Id)).IsTerminal(); iteration++)
        {
            await DispatchOnceAsync();
        }

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.LoopState.ShouldBeNull();
        stored.Steps.Single(x => x.Order == 1).Result.ShouldNotBeNull();

        var bodyDispatches = Dispatcher.Dispatched.Where(x => x.Step.Order == 2).ToList();
        bodyDispatches.Count.ShouldBe(2);
        bodyDispatches[0].LoopIterationIndex.ShouldBe(0);
        bodyDispatches[1].LoopIterationIndex.ShouldBe(1);
        bodyDispatches[1].LoopIterations.ShouldHaveSingleItem().Index.ShouldBe(0);
        Dispatcher.Dispatched.Select(x => x.RunId).ShouldBeUnique();
    }

    [Fact]
    public async Task Loop_should_stop_at_the_max_iterations_when_the_condition_is_never_met()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            null,
            null,
            steps:
            [
                new AutomationStep { Order = 1, Name = "Loop", LoopEndOrder = 2, MaxIterations = 2 },
                Step(2)
            ]
        );
        var run = (await StartRunAsync(automation))!;

        Dispatcher.Handler = input => Task.FromResult(
            input.Step.Order == 2 ? Completed("again", loopCompleted: false) : Completed()
        );

        for (var iteration = 0; iteration < 10 && !(await GetRunAsync(run.Id)).IsTerminal(); iteration++)
        {
            await DispatchOnceAsync();
        }

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.LoopState.ShouldBeNull();
        Dispatcher.Dispatched.Count(x => x.Step.Order == 2).ShouldBe(2);
    }

    [Fact]
    public async Task Loop_should_skip_its_body_when_the_loop_condition_is_not_met()
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            null,
            null,
            steps:
            [
                new AutomationStep
                {
                    Order = 1,
                    Name = "Loop",
                    LoopEndOrder = 3,
                    MaxIterations = 2,
                    Condition = "1 == 2"
                },
                Step(2),
                Step(3)
            ]
        );
        var run = (await StartRunAsync(automation))!;

        Dispatcher.Handler = input => Task.FromResult(
            input.Step.Order == 1 ? AutomationStepDispatchResult.FromStepResult(
                new AgentStepDispatchResultDto { Skipped = true, Status = AgentRunStatus.Completed, ErrorMessage = "Condition not met" }
            ) : Completed()
        );

        for (var iteration = 0; iteration < 10 && !(await GetRunAsync(run.Id)).IsTerminal(); iteration++)
        {
            await DispatchOnceAsync();
        }

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.Steps.Single(x => x.Order == 1).Status.ShouldBe(AutomationStepStatus.Skipped);
        stored.Steps.Where(x => x.Order is 2 or 3).ShouldAllBe(x => x.Status == AutomationStepStatus.Skipped);
        Dispatcher.Dispatched.Count(x => x.Step.Order != 1).ShouldBe(0);
    }

    [Fact]
    public async Task Dispatch_should_forward_the_trigger_data_and_full_step_list_to_the_target()
    {
        var agents = await CreateAgentsAsync(1);
        var firstStep = Step(1);
        firstStep.GoalCondition = "StepResults.Step1.Result != null";
        firstStep.WaitSeconds = 5;
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, firstStep, Step(2));

        automation.TriggerEventName = "FileChanged";
        automation.Steps[0].Condition = "EventData.Path != null";

        await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));

        var run = (await StartRunAsync(automation))!;

        await SetRunAsync(
            run.Id,
            x =>
            {
                x.TriggerEventName = "Manual";
                x.TriggerEventData = new Dictionary<string, string?> { ["Path"] = "invoice.pdf" };
                x.TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" };
            }
        );

        await DispatchOnceAsync();

        var dispatch = Dispatcher.Dispatched.ShouldHaveSingleItem();
        dispatch.TriggerEventName.ShouldBe("Manual");
        dispatch.TriggerEventData.ShouldBe(new Dictionary<string, string?> { ["Path"] = "invoice.pdf" });
        dispatch.TriggerParameters.ShouldBe(new Dictionary<string, string?> { ["Name"] = "Ada" });
        dispatch.Automation.Steps.Select(x => x.Order).ShouldBe([1, 2]);
        dispatch.Automation.Id.ShouldBe(automation.Id);
        dispatch.Step.GoalCondition.ShouldBe("StepResults.Step1.Result != null");
        dispatch.Step.WaitSeconds.ShouldBe(5);
    }

    [Fact]
    public async Task Dispatch_should_fail_a_run_that_already_exceeded_its_budget()
    {
        var run = await QueueRunAsync(Step(1), Step(2));

        await SetRunAsync(
            run.Id,
            x =>
            {
                x.MaxTokens = 10;
                x.TokensUsed = 11;
            }
        );

        var dispatched = await DispatchOnceAsync();

        dispatched.ShouldBe(0);
        Dispatcher.Dispatched.ShouldBeEmpty();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNull().ShouldContain("token limit");
        stored.Steps.ShouldAllBe(x => x.Status == AutomationStepStatus.Cancelled);
    }

    [Fact]
    public async Task Dispatch_should_fail_a_run_when_a_completed_step_pushes_it_over_budget()
    {
        var run = await QueueRunAsync(Step(1), Step(2));

        await SetRunAsync(run.Id, x => x.MaxTokens = 10);
        await ReportTokensOfFirstStepAsync(run, 11, AgentRunStatus.Completed);

        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNull().ShouldContain("token limit");
        stored.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Cancelled);
    }

    [Fact]
    public async Task Failed_step_usage_should_count_against_the_budget()
    {
        var run = await QueueRunAsync(Step(1, AutomationStepErrorPolicy.Continue), Step(2));
        Dispatcher.Handler = _ => Task.FromResult(Failed());

        await SetRunAsync(run.Id, x => x.MaxTokens = 10);
        await ReportTokensOfFirstStepAsync(run, 11, AgentRunStatus.Failed);

        await DispatchOnceAsync();
        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldHaveSingleItem().Step.Order.ShouldBe(1);

        var stored = await GetRunAsync(run.Id);
        stored.TokensUsed.ShouldBe(11);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNull().ShouldContain("token limit");
    }

    [Fact]
    public async Task Compensation_should_run_when_the_failed_step_spent_the_budget()
    {
        var run = await QueueRunAsync(Step(1, AutomationStepErrorPolicy.Compensate, compensateOrder: 2), Step(2));
        Dispatcher.Handler = input => Task.FromResult(input.Step.Order == 1 ? Failed() : Completed());

        await SetRunAsync(run.Id, x => x.MaxTokens = 10);
        await ReportTokensOfFirstStepAsync(run, 11, AgentRunStatus.Failed);

        await DispatchOnceAsync();
        await DispatchOnceAsync();

        var stored = await GetRunAsync(run.Id);
        stored.Status.ShouldBe(AutomationRunStatus.Failed);
        stored.ErrorMessage.ShouldBe("boom");
        stored.Steps.Single(x => x.Order == 2).Status.ShouldBe(AutomationStepStatus.Completed);
        Dispatcher.Dispatched.Single(x => x.Step.Order == 2).Automation.MaxTokens.ShouldBe(10);
    }

    [Fact]
    public async Task Dispatch_should_send_only_the_remaining_budget_to_the_agent()
    {
        var run = await QueueRunAsync(Step(1));

        await SetRunAsync(
            run.Id,
            x =>
            {
                x.MaxTokens = 10;
                x.TokensUsed = 7;
                x.MaxToolCalls = 5;
                x.ToolCallCount = 4;
            }
        );

        await DispatchOnceAsync();

        var automation = Dispatcher.Dispatched.ShouldHaveSingleItem().Automation;
        automation.MaxTokens.ShouldBe(3);
        automation.MaxToolCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Failed_steps_of_one_run_should_count_as_one_failure()
    {
        var automation = await CreateFailureLimitedAutomationAsync(
            2,
            Step(1, AutomationStepErrorPolicy.Continue),
            Step(2, AutomationStepErrorPolicy.Continue)
        );
        Dispatcher.Handler = _ => Task.FromResult(Failed());

        await RunToEndAsync(automation);
        (await IsActiveAsync(automation.Id)).ShouldBeTrue();
        JobManager.Args.ShouldBeEmpty();

        await RunToEndAsync(automation);
        (await IsActiveAsync(automation.Id)).ShouldBeFalse();
        ShouldHaveNotifiedOwner(automation, 2);
    }

    [Fact]
    public async Task The_paused_email_should_render_the_automation_and_the_failure_count()
    {
        var body = await ServiceProvider.GetRequiredService<ITemplateRenderer>().RenderAsync(
            OmniAgentEmailTemplates.Automations.Paused,
            new AutomationPausedEmailModel { AutomationName = "Morning briefing", FailureCount = 3 },
            "en"
        );

        body.ShouldContain("Morning briefing");
        body.ShouldContain("after 3 failed runs");
    }

    [Fact]
    public async Task A_completed_step_should_not_reset_the_failed_run_count()
    {
        var automation = await CreateFailureLimitedAutomationAsync(2, Step(1), Step(2));
        Dispatcher.Handler = input => Task.FromResult(input.Step.Order == 1 ? Completed() : Failed());

        await RunToEndAsync(automation);
        await RunToEndAsync(automation);

        (await IsActiveAsync(automation.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_completed_run_should_reset_the_failed_run_count()
    {
        var automation = await CreateFailureLimitedAutomationAsync(2, Step(1));

        foreach (var result in new[] { Failed(), Completed(), Failed() })
        {
            Dispatcher.Handler = _ => Task.FromResult(result);
            await RunToEndAsync(automation);
        }

        (await IsActiveAsync(automation.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Cancelled_runs_should_not_count_as_failures()
    {
        var automation = await CreateFailureLimitedAutomationAsync(2, Step(1));
        Dispatcher.Handler = _ => Task.FromResult(Failed());

        await RunToEndAsync(automation);
        await CancelRunAsync((await StartRunAsync(automation))!.Id);
        (await IsActiveAsync(automation.Id)).ShouldBeTrue();

        await RunToEndAsync(automation);
        (await IsActiveAsync(automation.Id)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_run_that_fails_before_dispatch_should_count_as_a_failure(bool expired)
    {
        var automation = await CreateFailureLimitedAutomationAsync(1, Step(1));
        var run = (await StartRunAsync(automation))!;

        await SetRunAsync(
            run.Id,
            x =>
            {
                if (expired)
                {
                    x.DeadlineUtc = DateTime.UtcNow.AddMinutes(-1);
                }
                else
                {
                    x.MaxTokens = 10;
                    x.TokensUsed = 11;
                }
            }
        );

        await DispatchOnceAsync();

        Dispatcher.Dispatched.ShouldBeEmpty();
        (await IsActiveAsync(automation.Id)).ShouldBeFalse();
        ShouldHaveNotifiedOwner(automation, 1);
    }

    private void ShouldHaveNotifiedOwner(Automation automation, int failureCount)
    {
        var args = JobManager.Args.ShouldHaveSingleItem().ShouldBeOfType<EmailSendJobArgs>();
        var model = args.Model.ShouldBeOfType<AutomationPausedEmailModel>();

        args.UserId.ShouldBe(automation.UserId);
        model.AutomationName.ShouldBe(automation.Name);
        model.FailureCount.ShouldBe(failureCount);
    }

    private async Task<Automation> CreateFailureLimitedAutomationAsync(int maxConsecutiveFailures, params AutomationStep[] steps)
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(agents[0].Id, null, null, steps);

        automation.MaxConsecutiveFailures = maxConsecutiveFailures;

        return await WithUnitOfWorkAsync(() => Automations.UpdateAsync(automation, autoSave: true));
    }

    private async Task RunToEndAsync(Automation automation)
    {
        var run = (await StartRunAsync(automation))!;

        for (var attempt = 0; attempt < 10 && !(await GetRunAsync(run.Id)).IsTerminal(); attempt++)
        {
            await DispatchOnceAsync();
        }

        (await GetRunAsync(run.Id)).IsTerminal().ShouldBeTrue();
    }

    private async Task<bool> IsActiveAsync(Guid automationId) =>
        (await WithUnitOfWorkAsync(() => Automations.GetAsync(automationId))).IsActive;

    private Task ReportTokensOfFirstStepAsync(AutomationRun run, long tokens, AgentRunStatus status)
    {
        var first = run.Steps.Single(x => x.Order == 1);

        return WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>().InsertAsync(
                new AgentRun(first.AgentRunId)
                {
                    AgentId = first.TargetAgentId!.Value,
                    AutomationId = run.AutomationId,
                    AutomationName = run.AutomationName,
                    TokensUsed = tokens,
                    Status = status
                },
                autoSave: true
            )
        );
    }
}