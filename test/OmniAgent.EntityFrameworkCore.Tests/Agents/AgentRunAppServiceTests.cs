using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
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

public class AgentRunAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAgentRunAppService RunService => ServiceProvider.GetRequiredService<IAgentRunAppService>();

    private IRepository<AgentRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>();

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    [Fact]
    public async Task Report_Should_Store_The_Run_With_Its_Steps_And_Replace_Them_On_The_Final_Report()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 0);

        await ReportAsync(agentId, run);

        run.Status = AgentRunStatus.Completed;
        run.Steps =
        [
            new AgentStepRunDto
            {
                Order = 1,
                Name = "Step",
                Status = AgentStepStatus.Completed,
                ToolCalls = [new AutomationToolCallDto { PluginName = "P", FunctionName = "F", Success = true }]
            }
        ];
        await ReportAsync(agentId, run);

        var stored = await WithUnitOfWorkAsync(() => RunService.GetAsync(run.Id));
        stored.Status.ShouldBe(AgentRunStatus.Completed);
        stored.Steps.ShouldHaveSingleItem().ToolCalls.ShouldHaveSingleItem().FunctionName.ShouldBe("F");
        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == run.Id))).ShouldBe(1);
    }

    [Fact]
    public async Task Report_Should_Detect_A_Run_That_Is_Started_Again()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 5);

        (await ReportAsync(agentId, run)).AlreadyStarted.ShouldBeFalse();
        (await ReportAsync(agentId, run)).AlreadyStarted.ShouldBeFalse();

        run.Status = AgentRunStatus.Completed;
        (await ReportAsync(agentId, run)).AlreadyStarted.ShouldBeFalse();

        run.Status = AgentRunStatus.Running;
        run.StartTime = DateTime.UtcNow;
        (await ReportAsync(agentId, run)).AlreadyStarted.ShouldBeTrue();

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).Status.ShouldBe(AgentRunStatus.Completed);
    }

    [Fact]
    public async Task Report_Should_Hand_Back_A_Finished_Step_When_The_Run_Is_Started_Again()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 5);

        await ReportAsync(agentId, run);

        run.Status = AgentRunStatus.Completed;
        run.Steps =
        [
            new AgentStepRunDto
            {
                Order = 1,
                Name = "Step",
                Status = AgentStepStatus.Completed,
                OutputSummary = "done",
                Duration = TimeSpan.FromSeconds(3)
            }
        ];
        await ReportAsync(agentId, run);

        run.Status = AgentRunStatus.Running;
        run.StartTime = DateTime.UtcNow;
        var report = await ReportAsync(agentId, run);

        report.AlreadyStarted.ShouldBeTrue();
        report.ExistingStepResult.ShouldNotBeNull();
        report.ExistingStepResult.Success.ShouldBeTrue();
        report.ExistingStepResult.Result.ShouldBe("done");
        report.ExistingStepResult.Status.ShouldBe(AgentRunStatus.Completed);
    }

    [Fact]
    public async Task Report_Should_Restart_A_Run_That_Did_Not_Finish()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 5);
        var originalStart = run.StartTime;
        await ReportAsync(agentId, run);

        run.StartTime = DateTime.UtcNow;
        var report = await ReportAsync(agentId, run);

        report.AlreadyStarted.ShouldBeFalse();
        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).StartTime.ShouldBeGreaterThan(originalStart);
    }

    [Fact]
    public async Task Report_Should_Truncate_Oversized_Text()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Failed, 0);
        run.ErrorMessage = new string('x', AgentRunLimits.MaxErrorLength + 500);

        await ReportAsync(agentId, run);

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).ErrorMessage!.Length.ShouldBe(AgentRunLimits.MaxErrorLength);
    }

    [Fact]
    public async Task Cancel_Should_Mark_A_Running_Run_As_Cancelled()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 0);
        await ReportAsync(agentId, run);

        await WithUnitOfWorkAsync(() => RunService.CancelAsync(run.Id));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).Status.ShouldBe(AgentRunStatus.Cancelled);
    }

    [Fact]
    public async Task CancelAll_Should_Cancel_Every_Running_Run_Of_The_Agent()
    {
        var (agentId, automationId) = await SeedAsync();
        var running = NewRun(automationId, AgentRunStatus.Running, 0);
        var completed = NewRun(automationId, AgentRunStatus.Completed, 1);
        await ReportAsync(agentId, running);
        await ReportAsync(agentId, completed);

        await WithUnitOfWorkAsync(() => RunService.CancelAllAsync(agentId));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(running.Id))).Status.ShouldBe(AgentRunStatus.Cancelled);
        (await WithUnitOfWorkAsync(() => Runs.GetAsync(completed.Id))).Status.ShouldBe(AgentRunStatus.Completed);
    }

    [Fact]
    public async Task Cleanup_Job_Should_Delete_Only_Runs_Older_Than_The_Retention_Period()
    {
        var (agentId, automationId) = await SeedAsync();
        await WithUnitOfWorkAsync(
            () => GetRequiredService<ISettingManager>().SetGlobalAsync(OmniAgentSettings.Agent.Automation.RunRetentionDays, "10")
        );
        var old = NewRun(automationId, AgentRunStatus.Completed, 0);
        old.StartTime = DateTime.UtcNow.AddDays(-30);
        var fresh = NewRun(automationId, AgentRunStatus.Completed, 0);
        fresh.StartTime = DateTime.UtcNow.AddDays(-1);
        await ReportAsync(agentId, old);
        await ReportAsync(agentId, fresh);

        await WithUnitOfWorkAsync(() => ServiceProvider.GetRequiredService<IAgentRunCleanUpJob>().ExecuteAsync());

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
            var stored = new AgentRun(Guid.NewGuid())
            {
                AgentId = agentId,
                AutomationId = automationId,
                AutomationName = "Nightly",
                StartTime = DateTime.UtcNow.AddHours(-2),
                LastHeartbeatAtUtc = oldHeartbeat,
                Status = AgentRunStatus.Running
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
        var run = NewRun(automationId, AgentRunStatus.Completed, 30);
        await ReportAsync(agentId, run);
        var heartbeatBefore = (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).LastHeartbeatAtUtc;

        await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(run.Id));

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).LastHeartbeatAtUtc.ShouldBe(heartbeatBefore);
    }

    [Fact]
    public async Task Heartbeat_Should_Report_A_Cancelled_Agent_Run()
    {
        var (agentId, automationId) = await SeedAsync();
        var run = NewRun(automationId, AgentRunStatus.Running, 0);
        await ReportAsync(agentId, run);

        (await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(run.Id))).Cancelled.ShouldBeFalse();

        await WithUnitOfWorkAsync(() => RunService.CancelAsync(run.Id));

        (await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(run.Id))).Cancelled.ShouldBeTrue();
    }

    [Fact]
    public async Task Heartbeat_Should_Report_A_Cancelled_Automation_Run_To_Its_Target_Agent_Only()
    {
        var (agentId, automationId) = await SeedAsync();
        var automation = await WithUnitOfWorkAsync(() => Automations.GetAsync(automationId));
        var automationRun = (await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>()
                .StartAsync(new AutomationRunStartInput { Automation = automation, TriggerType = AutomationType.Manual })
        ))!;
        var agentRunId = automationRun.Steps[0].AgentRunId;
        var run = NewRun(automationId, AgentRunStatus.Running, 0);
        run.Id = agentRunId;
        await ReportAsync(agentId, run);

        (await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(agentRunId))).Cancelled.ShouldBeFalse();

        await WithUnitOfWorkAsync(
            () => ActivatorUtilities
                .CreateInstance<AutomationRunCanceller>(ServiceProvider, Substitute.For<IAutomationStepDispatcher>())
                .CancelRunAsync(automationRun.Id)
        );

        (await AsAgentAsync(agentId, () => RunService.HeartbeatRunForClientAsync(agentRunId))).Cancelled.ShouldBeTrue();
        (await AsAgentAsync(Guid.NewGuid(), () => RunService.HeartbeatRunForClientAsync(agentRunId))).Cancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task Late_Report_Of_A_Chat_Run_Should_Be_Accepted_After_Its_Step_Moved_To_A_New_Run()
    {
        var (agentId, _) = await SeedAsync();
        var run = await WithUnitOfWorkAsync(
            () => Runs.InsertAsync(
                new AgentRun(Guid.NewGuid())
                {
                    AgentId = agentId,
                    AutomationName = "Chat",
                    StartTime = DateTime.UtcNow,
                    Status = AgentRunStatus.Running
                },
                autoSave: true
            )
        );

        await ReportAsync(agentId, new AgentRunDto { Id = run.Id, AutomationName = run.AutomationName, StartTime = run.StartTime, Status = AgentRunStatus.Completed });

        (await WithUnitOfWorkAsync(() => Runs.GetAsync(run.Id))).Status.ShouldBe(AgentRunStatus.Completed);
    }

    private static AgentRunDto NewRun(Guid automationId, AgentRunStatus status, int minutesAgo) =>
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

    private Task<AgentRunReportResultDto> ReportAsync(Guid agentId, AgentRunDto run) =>
        AsAgentAsync(agentId, () => RunService.ReportRunForClientAsync(run));

    private Task<(Guid AgentId, Guid AutomationId)> SeedAsync() => WithUnitOfWorkAsync(SeedCoreAsync);

    private async Task<(Guid AgentId, Guid AutomationId)> SeedCoreAsync()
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
            UserId = CurrentUserId,
            Name = "Nightly",
            Description = "Runs",
            Steps = [new AutomationStep { Order = 1, Name = "Run", TargetAgentId = agent.Id }]
        };

        await Automations.InsertAsync(automation, autoSave: true);

        return (agent.Id, automation.Id);
    }
}