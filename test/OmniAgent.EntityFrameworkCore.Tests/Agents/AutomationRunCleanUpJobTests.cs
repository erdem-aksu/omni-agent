using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunCleanUpJobTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IRepository<AutomationRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    private IRepository<AutomationStepRun, Guid> StepRuns => ServiceProvider.GetRequiredService<IRepository<AutomationStepRun, Guid>>();

    [Fact]
    public async Task Cleanup_Should_Delete_Only_Terminal_Runs_Finished_Before_The_Retention_Period_With_Their_Steps()
    {
        await SetRetentionDaysAsync("90");
        var oldCompleted = await CreateRunAsync(AutomationRunStatus.Completed, DateTime.UtcNow.AddDays(-100), stepCount: 2);
        var oldFailed = await CreateRunAsync(AutomationRunStatus.Failed, DateTime.UtcNow.AddDays(-100));
        var oldWaiting = await CreateRunAsync(AutomationRunStatus.Waiting, null);
        var freshCompleted = await CreateRunAsync(AutomationRunStatus.Completed, DateTime.UtcNow.AddDays(-1), stepCount: 1);

        await ExecuteJobAsync();

        var remaining = (await WithUnitOfWorkAsync(() => Runs.GetListAsync())).Select(x => x.Id).ToList();
        remaining.ShouldNotContain(oldCompleted);
        remaining.ShouldNotContain(oldFailed);
        remaining.ShouldContain(oldWaiting);
        remaining.ShouldContain(freshCompleted);
        (await WithUnitOfWorkAsync(() => StepRuns.CountAsync(x => x.AutomationRunId == oldCompleted))).ShouldBe(0);
        (await WithUnitOfWorkAsync(() => StepRuns.CountAsync(x => x.AutomationRunId == freshCompleted))).ShouldBe(1);
    }

    [Fact]
    public async Task Cleanup_Should_Keep_An_Old_Run_That_Is_Still_The_Parent_Of_A_Run()
    {
        await SetRetentionDaysAsync("90");
        var oldParent = await CreateRunAsync(AutomationRunStatus.Failed, DateTime.UtcNow.AddDays(-100));
        await CreateRunAsync(AutomationRunStatus.Running, null, parentRunId: oldParent);

        await ExecuteJobAsync();

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == oldParent))).ShouldBe(1);
    }

    [Fact]
    public async Task Cleanup_Should_Do_Nothing_When_Retention_Is_Zero()
    {
        await SetRetentionDaysAsync("0");
        var oldCompleted = await CreateRunAsync(AutomationRunStatus.Completed, DateTime.UtcNow.AddDays(-400));

        await ExecuteJobAsync();

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == oldCompleted))).ShouldBe(1);
    }

    private Task SetRetentionDaysAsync(string days) =>
        WithUnitOfWorkAsync(() => GetRequiredService<ISettingManager>().SetGlobalAsync(OmniAgentSettings.Agent.Automation.RunRetentionDays, days));

    private Task ExecuteJobAsync() =>
        WithUnitOfWorkAsync(() => ServiceProvider.GetRequiredService<IAutomationRunCleanUpJob>().ExecuteAsync());

    private Task<Guid> CreateRunAsync(AutomationRunStatus status, DateTime? endTime, int stepCount = 0, Guid? parentRunId = null) =>
        WithUnitOfWorkAsync(async () =>
        {
            var run = new AutomationRun(Guid.NewGuid())
            {
                OwnerUserId = CurrentUserId,
                AutomationName = "Nightly",
                ParentRunId = parentRunId,
                StartTime = (endTime ?? DateTime.UtcNow).AddMinutes(-1),
                EndTime = endTime,
                Status = status
            };

            for (var order = 1; order <= stepCount; order++)
            {
                run.Steps.Add(
                    new AutomationStepRun(Guid.NewGuid())
                    {
                        Order = order,
                        Name = $"Step {order}",
                        AgentRunId = Guid.NewGuid(),
                        Status = AutomationStepStatus.Completed,
                        Step = new AutomationStep { Order = order, Name = $"Step {order}" }
                    }
                );
            }

            await Runs.InsertAsync(run, autoSave: true);

            return run.Id;
        });
}