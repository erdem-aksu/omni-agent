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
public class StaleAgentRunJobTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IRepository<AgentRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>();

    private IStaleAgentRunJob Job => ServiceProvider.GetRequiredService<IStaleAgentRunJob>();

    [Fact]
    public async Task Job_Should_Keep_Runs_With_A_Fresh_Heartbeat_On_Online_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow);
        var run = await InsertRunAsync(
            agentId,
            automationId,
            AgentRunStatus.Running,
            DateTime.UtcNow.AddMinutes(-30),
            DateTime.UtcNow
        );

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        (await GetRunAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Running);
    }

    [Fact]
    public async Task Job_Should_Keep_Fresh_Runs_On_Offline_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow.AddHours(-1));
        var run = await InsertRunAsync(agentId, automationId, AgentRunStatus.Running, DateTime.UtcNow);

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        (await GetRunAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Running);
    }

    [Fact]
    public async Task Job_Should_Not_Touch_Finished_Runs_On_Offline_Nodes()
    {
        var (agentId, automationId) = await SeedAsync(DateTime.UtcNow.AddHours(-1));
        var run = await InsertRunAsync(
            agentId,
            automationId,
            AgentRunStatus.Completed,
            DateTime.UtcNow.AddMinutes(-30)
        );

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        var stored = await GetRunAsync(run.Id);

        stored.Status.ShouldBe(AgentRunStatus.Completed);
        stored.EndTime.ShouldBeNull();
    }

    private Task<AgentRun> InsertRunAsync(
        Guid agentId,
        Guid automationId,
        AgentRunStatus status,
        DateTime startTime,
        DateTime? lastHeartbeatAtUtc = null) =>
        WithUnitOfWorkAsync(async () =>
        {
            var run = new AgentRun(Guid.NewGuid())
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

    private Task<AgentRun> GetRunAsync(Guid id) =>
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
            UserId = CurrentUserId,
            Name = "Nightly",
            Description = "Runs",
            Steps = [new AutomationStep { Order = 1, Name = "Run", TargetAgentId = agent.Id }]
        };

        await ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>().InsertAsync(automation, autoSave: true);

        return (agent.Id, automation.Id);
    }
}