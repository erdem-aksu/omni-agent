using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AutomationRunAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAutomationRunAppService RunService => ServiceProvider.GetRequiredService<IAutomationRunAppService>();

    private IRepository<AutomationRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    [Fact]
    public async Task Report_Should_Store_The_Run_With_Its_Steps_And_Replace_Them_On_The_Final_Report()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AutomationRunStatus.Running, 0);

        await ReportAsync(agentId, run);

        run.Status = AutomationRunStatus.Completed;
        run.Steps =
        [
            new AutomationStepRunDto
            {
                Order = 1,
                Name = "Step",
                Status = AutomationStepStatus.Completed,
                ToolCalls = [new AutomationToolCallDto { PluginName = "P", FunctionName = "F", Success = true }]
            }
        ];
        await ReportAsync(agentId, run);

        var stored = await WithUnitOfWorkAsync(() => RunService.GetAsync(run.Id));
        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.Steps.ShouldHaveSingleItem().ToolCalls.ShouldHaveSingleItem().FunctionName.ShouldBe("F");
        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == run.Id))).ShouldBe(1);
    }

    [Fact]
    public async Task Report_Should_Truncate_Oversized_Text()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AutomationRunStatus.Failed, 0);
        run.ErrorMessage = new string('x', AutomationRunLimits.MaxErrorLength + 500);

        await ReportAsync(agentId, run);

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).ErrorMessage!.Length.ShouldBe(AutomationRunLimits.MaxErrorLength);
    }

    [Fact]
    public async Task Consecutive_Failures_Should_Pause_The_Automation()
    {
        var (agentId, automationId) = await SeedAsync(maxConsecutiveFailures: 2);

        var first = await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.Failed, 1));
        first.AutomationPaused.ShouldBeFalse();
        first.ConsecutiveFailures.ShouldBe(1);

        var second = await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.BudgetExceeded, 2));
        second.AutomationPaused.ShouldBeTrue();

        (await WithUnitOfWorkAsync(() => Automations.GetAsync(automationId))).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task A_Completed_Run_Should_Reset_The_Failure_Count()
    {
        var (agentId, automationId) = await SeedAsync(maxConsecutiveFailures: 2);

        await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.Failed, 1));
        await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.Completed, 2));
        var result = await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.Failed, 3));

        result.AutomationPaused.ShouldBeFalse();
        (await WithUnitOfWorkAsync(() => Automations.GetAsync(automationId))).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Cancelled_Runs_Should_Not_Count_As_Failures()
    {
        var (agentId, automationId) = await SeedAsync(maxConsecutiveFailures: 1);

        var result = await ReportAsync(agentId, NewRun(automationId, AutomationRunStatus.Cancelled, 1));

        result.AutomationPaused.ShouldBeFalse();
        (await WithUnitOfWorkAsync(() => Automations.GetAsync(automationId))).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Report_Should_Ignore_Automations_Of_Another_Agent()
    {
        var (_, automationId) = await SeedAsync();
        var (otherAgentId, _) = await SeedAsync();
        var run = NewRun(automationId, AutomationRunStatus.Failed, 0);

        await ReportAsync(otherAgentId, run);

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == run.Id))).ShouldBe(0);
    }

    [Fact]
    public async Task Cancel_Should_Mark_A_Running_Run_As_Cancelled()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AutomationRunStatus.Running, 0);
        await ReportAsync(agentId, run);

        await WithUnitOfWorkAsync(() => RunService.CancelAsync(run.Id));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).Status.ShouldBe(AutomationRunStatus.Cancelled);
    }

    [Fact]
    public async Task CancelAll_Should_Cancel_Every_Running_Run_Of_The_Agent()
    {
        var (agentId, automationId) = await SeedAsync();
        var running = NewRun(automationId, AutomationRunStatus.Running, 0);
        var completed = NewRun(automationId, AutomationRunStatus.Completed, 1);
        await ReportAsync(agentId, running);
        await ReportAsync(agentId, completed);

        await WithUnitOfWorkAsync(() => RunService.CancelAllAsync(agentId));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(running.Id))).Status.ShouldBe(AutomationRunStatus.Cancelled);
        (await WithUnitOfWorkAsync(() => Runs.GetAsync(completed.Id))).Status.ShouldBe(AutomationRunStatus.Completed);
    }

    [Fact]
    public async Task Cleanup_Job_Should_Delete_Only_Runs_Older_Than_The_Retention_Period()
    {
        var (agentId, automationId) = await SeedAsync();
        await WithUnitOfWorkAsync(
            () => GetRequiredService<ISettingManager>().SetGlobalAsync(OmniAgentSettings.Agent.Automation.RunRetentionDays, "10")
        );
        var old = NewRun(automationId, AutomationRunStatus.Completed, 0);
        old.StartTime = DateTime.UtcNow.AddDays(-30);
        var fresh = NewRun(automationId, AutomationRunStatus.Completed, 0);
        fresh.StartTime = DateTime.UtcNow.AddDays(-1);
        await ReportAsync(agentId, old);
        await ReportAsync(agentId, fresh);

        await WithUnitOfWorkAsync(() => ServiceProvider.GetRequiredService<IAutomationRunCleanUpJob>().ExecuteAsync());

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == old.Id))).ShouldBe(0);
        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == fresh.Id))).ShouldBe(1);
    }

    [Fact]
    public async Task Heartbeat_Should_Refresh_The_Lease_Of_A_Running_Run()
    {
        var (agentId, automationId) = await SeedAsync();
        var oldHeartbeat = DateTime.UtcNow.AddHours(-1);
        var run = await WithUnitOfWorkAsync(async () =>
        {
            var stored = new AutomationRun(Guid.NewGuid())
            {
                AgentId = agentId,
                AutomationId = automationId,
                AutomationName = "Nightly",
                StartTime = DateTime.UtcNow.AddHours(-2),
                LastHeartbeatAtUtc = oldHeartbeat,
                Status = AutomationRunStatus.Running
            };

            await Runs.InsertAsync(stored, autoSave: true);

            return stored;
        });

        await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(run.Id));

        var heartbeat = (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).LastHeartbeatAtUtc;
        heartbeat.ShouldNotBeNull();
        heartbeat.Value.ShouldBeGreaterThan(oldHeartbeat);
    }

    [Fact]
    public async Task Heartbeat_Should_Not_Touch_A_Finished_Run()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AutomationRunStatus.Completed, 30);
        await ReportAsync(agentId, run);
        var heartbeatBefore = (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).LastHeartbeatAtUtc;

        await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(run.Id));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).LastHeartbeatAtUtc.ShouldBe(heartbeatBefore);
    }

    private static AutomationRunDto NewRun(Guid automationId, AutomationRunStatus status, int minutesAgo) =>
        new()
        {
            Id = Guid.NewGuid(),
            AutomationId = automationId,
            StartTime = DateTime.UtcNow.AddMinutes(-minutesAgo),
            Status = status
        };

    private async Task<T> AsAgentAsync<T>(Guid agentId, Func<Task<T>> action)
    {
        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                OmniAgentPermissions.AgentApp.Default,
                ClientPermissionValueProvider.ProviderName,
                AgentClientConsts.ClientId,
                true
            )
        );

        var identity = new ClaimsIdentity(
            [new Claim(AbpClaimTypes.ClientId, AgentClientConsts.ClientId), new Claim(AgentClientConsts.ClaimType, agentId.ToString())],
            "Test"
        );

        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(identity)))
        {
            return await WithUnitOfWorkAsync(action);
        }
    }

    private Task AsAgentAsync(Guid agentId, Func<Task> action) =>
        AsAgentAsync(
            agentId,
            async () =>
            {
                await action();
                return true;
            }
        );

    private Task<AutomationRunReportResultDto> ReportAsync(Guid agentId, AutomationRunDto run) =>
        AsAgentAsync(agentId, () => RunService.ReportRunForClientAsync(run));

    private Task<(Guid AgentId, Guid AutomationId)> SeedAsync(int? maxConsecutiveFailures = null) =>
        WithUnitOfWorkAsync(() => SeedCoreAsync(maxConsecutiveFailures));

    private async Task<(Guid AgentId, Guid AutomationId)> SeedCoreAsync(int? maxConsecutiveFailures)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
        {
            await userRepository.InsertAsync(new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"), autoSave: true);
        }

        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Stopped,
            UserId = CurrentUserId,
            NodeId = node.Id
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        var automation = new Automation
        {
            AgentId = agent.Id,
            Name = "Nightly",
            Description = "Runs",
            MaxConsecutiveFailures = maxConsecutiveFailures
        };

        await Automations.InsertAsync(automation, autoSave: true);

        return (agent.Id, automation.Id);
    }
}