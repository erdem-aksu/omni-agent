using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class StaleAutomationRunJobTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IRepository<AutomationRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    private IStaleAutomationRunJob Job => ServiceProvider.GetRequiredService<IStaleAutomationRunJob>();

    [Fact]
    public async Task Job_Should_Keep_Runs_With_A_Fresh_Heartbeat_On_Online_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow);
        var run = await InsertRunAsync(
            agentId,
            automationId,
            AutomationRunStatus.Running,
            DateTime.UtcNow.AddMinutes(-30),
            DateTime.UtcNow
        );

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        (await GetRunAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Running);
    }

    [Fact]
    public async Task Job_Should_Keep_Fresh_Runs_On_Offline_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow.AddHours(-1));
        var run = await InsertRunAsync(agentId, automationId, AutomationRunStatus.Running, DateTime.UtcNow);

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        (await GetRunAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Running);
    }

    [Fact]
    public async Task Job_Should_Not_Touch_Finished_Runs_On_Offline_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow.AddHours(-1));
        var run = await InsertRunAsync(
            agentId,
            automationId,
            AutomationRunStatus.Completed,
            DateTime.UtcNow.AddMinutes(-30)
        );

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        var stored = await GetRunAsync(run.Id);

        stored.Status.ShouldBe(AutomationRunStatus.Completed);
        stored.EndTime.ShouldBeNull();
    }

    private Task<AutomationRun> InsertRunAsync(
        Guid agentId,
        Guid automationId,
        AutomationRunStatus status,
        DateTime startTime,
        DateTime? lastHeartbeatAtUtc = null) =>
        WithUnitOfWorkAsync(async () =>
        {
            var run = new AutomationRun(Guid.NewGuid())
            {
                AgentId = agentId,
                AutomationId = automationId,
                AutomationName = "Nightly",
                StartTime = startTime,
                LastHeartbeatAtUtc = lastHeartbeatAtUtc,
                Status = status
            };

            await Runs.InsertAsync(run, autoSave: true);

            return run;
        });

    private Task<AutomationRun> GetRunAsync(Guid id) =>
        WithUnitOfWorkAsync(async () =>
        {
            var query = await Runs.WithDetailsAsync(x => x.Steps);

            return await Runs.AsyncExecuter.FirstAsync(query.Where(x => x.Id == id));
        });

    private Task<(Guid AgentId, Guid AutomationId)> SeedAsync(DateTime lastHeartbeatAtUtc) =>
        WithUnitOfWorkAsync(() => SeedCoreAsync(lastHeartbeatAtUtc));

    private async Task<(Guid AgentId, Guid AutomationId)> SeedCoreAsync(DateTime lastHeartbeatAtUtc)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
        {
            await userRepository.InsertAsync(
                new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"),
                autoSave: true
            );
        }

        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10,
            LastHeartbeatAtUtc = lastHeartbeatAtUtc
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
            Description = "Runs"
        };

        await ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>().InsertAsync(automation, autoSave: true);

        return (agent.Id, automation.Id);
    }
}