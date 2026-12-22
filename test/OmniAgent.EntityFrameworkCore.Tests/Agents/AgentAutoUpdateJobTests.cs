using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Agents.Jobs;
using OmniAgent.BackgroundJobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

public class AgentAutoUpdateJobTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private const string LatestVersion = "2.0.0";

    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAgentAutoUpdateJob Job => ServiceProvider.GetRequiredService<IAgentAutoUpdateJob>();

    private IRepository<Agent, Guid> AgentRepository => ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();

    private FakeJobManager JobManager => (FakeJobManager)ServiceProvider.GetRequiredService<IHangfireJobManager>();

    public AgentAutoUpdateJobTests() => JobManager.Reset();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IHangfireJobManager>(new FakeJobManager()));
    }

    [Fact]
    public async Task Job_Should_Do_Nothing_When_Auto_Update_Is_Disabled()
    {
        await ConfigureAsync(autoUpdateEnabled: false);
        var agentId = await SeedAgentAsync(AgentStatus.Running, "1.0.0");

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        var agent = await GetAgentAsync(agentId);
        agent.Status.ShouldBe(AgentStatus.Running);
        agent.Version.ShouldBe("1.0.0");
        JobManager.Enqueued.ShouldBe(0);
    }

    [Fact]
    public async Task Job_Should_Only_Upgrade_Outdated_Eligible_Agents()
    {
        await ConfigureAsync(autoUpdateEnabled: true);

        var runningId = await SeedAgentAsync(AgentStatus.Running, "1.0.0");
        var stoppedId = await SeedAgentAsync(AgentStatus.Stopped, "1.0.0");
        var upToDateId = await SeedAgentAsync(AgentStatus.Running, LatestVersion);
        var draftId = await SeedAgentAsync(AgentStatus.Draft, "1.0.0");
        var suspendedId = await SeedAgentAsync(AgentStatus.Suspended, "1.0.0");
        var deletedId = await SeedAgentAsync(AgentStatus.Running, "1.0.0", isDeleted: true);

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        (await GetAgentAsync(runningId)).Status.ShouldBe(AgentStatus.Creating);
        (await GetAgentAsync(stoppedId)).Status.ShouldBe(AgentStatus.Creating);
        (await GetAgentAsync(upToDateId)).Status.ShouldBe(AgentStatus.Running);
        (await GetAgentAsync(draftId)).Status.ShouldBe(AgentStatus.Draft);
        (await GetAgentAsync(suspendedId)).Status.ShouldBe(AgentStatus.Suspended);

        var args = JobManager.Args.OfType<AgentCreateJobArgs>().ToList();
        args.Count.ShouldBe(2);
        args.ShouldContain(x => x.Id == runningId && x.ShouldStart);
        args.ShouldContain(x => x.Id == stoppedId && !x.ShouldStart);
        args.ShouldAllBe(
            x => x.Id != upToDateId && x.Id != draftId && x.Id != suspendedId && x.Id != deletedId
        );
    }

    [Fact]
    public async Task Job_Should_Upgrade_At_Most_One_Batch_Per_Pass()
    {
        await ConfigureAsync(autoUpdateEnabled: true);

        var agentIds = new List<Guid>();
        for (var i = 0; i < AgentAutoUpdateJobConsts.BatchSize + 2; i++)
        {
            agentIds.Add(await SeedAgentAsync(AgentStatus.Stopped, "1.0.0"));
        }

        await WithUnitOfWorkAsync(() => Job.ExecuteAsync());

        JobManager.Enqueued.ShouldBe(AgentAutoUpdateJobConsts.BatchSize);

        var agents = await WithUnitOfWorkAsync(() => AgentRepository.GetListAsync());
        agents.Count(x => x.Status == AgentStatus.Creating).ShouldBe(AgentAutoUpdateJobConsts.BatchSize);
        agents.Count(x => x.Status == AgentStatus.Stopped && x.Version == "1.0.0").ShouldBe(2);
        agents.Select(x => x.Id).ShouldBe(agentIds, ignoreOrder: true);
    }

    private Task ConfigureAsync(bool autoUpdateEnabled) =>
        WithUnitOfWorkAsync(async () =>
        {
            var settingManager = ServiceProvider.GetRequiredService<ISettingManager>();

            await settingManager.SetGlobalAsync(OmniAgentSettings.Agent.LatestVersion, LatestVersion);
            await settingManager.SetGlobalAsync(
                OmniAgentSettings.Agent.AutoUpdateEnabled,
                autoUpdateEnabled ? "true" : "false"
            );
        });

    private Task<Agent> GetAgentAsync(Guid id) => WithUnitOfWorkAsync(() => AgentRepository.GetAsync(id));

    private Task<Guid> SeedAgentAsync(AgentStatus status, string version, bool isDeleted = false) =>
        WithUnitOfWorkAsync(async () =>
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
                MaxAgents = 100
            };

            await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

            var agent = new Agent
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = version,
                Status = status,
                UserId = CurrentUserId,
                NodeId = node.Id,
                IsDeleted = isDeleted
            };

            await AgentRepository.InsertAsync(agent, autoSave: true);

            return agent.Id;
        });
}