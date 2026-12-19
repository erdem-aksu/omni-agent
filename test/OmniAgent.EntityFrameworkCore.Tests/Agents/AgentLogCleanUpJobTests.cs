using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.SettingManagement;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentLogCleanUpJobTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    [Fact]
    public async Task Audit_Entries_Should_Outlive_Regular_Logs()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var settingManager = GetRequiredService<ISettingManager>();
                await settingManager.SetGlobalAsync(OmniAgentSettings.Agent.LogRetentionDays, "14");
                await settingManager.SetGlobalAsync(OmniAgentSettings.Agent.AuditLogRetentionDays, "365");

                var agentId = await CreateAgentAsync();
                var logs = ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>();

                var oldRegular = await CreateLogAsync(agentId, "Old regular", 30);
                var oldAudit = await CreateLogAsync(agentId, $"{AgentLogAuditPrefix.Value} Tool Old.Run", 30);
                var ancientAudit = await CreateLogAsync(agentId, $"{AgentLogAuditPrefix.Value} Tool Ancient.Run", 400);
                var freshRegular = await CreateLogAsync(agentId, "Fresh regular", 1);

                await ServiceProvider.GetRequiredService<IAgentLogCleanUpJob>().ExecuteAsync();

                var remaining = (await logs.GetListAsync()).Select(x => x.Id).ToList();
                remaining.ShouldNotContain(oldRegular);
                remaining.ShouldNotContain(ancientAudit);
                remaining.ShouldContain(oldAudit);
                remaining.ShouldContain(freshRegular);
            }
        );
    }

    private async Task<Guid> CreateAgentAsync()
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

        return agent.Id;
    }

    private async Task<Guid> CreateLogAsync(Guid agentId, string message, int ageDays)
    {
        var log = new AgentLog(Guid.NewGuid()) { AgentId = agentId, Message = message };

        await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>().InsertAsync(log, autoSave: true);

        log.CreationTime = DateTime.Now.AddDays(-ageDays);
        await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>().UpdateAsync(log, autoSave: true);

        return log.Id;
    }
}