using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentRunReportAuthorizationTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAgentRunAppService RunService => ServiceProvider.GetRequiredService<IAgentRunAppService>();

    private IRepository<AgentRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>();

    // The test base allows everything; these tests need the real permission checks.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
    }

    [Fact]
    public async Task Agent_of_the_same_owner_should_report_a_dispatched_step_run()
    {
        var (_, automationId) = await SeedAsync(CurrentUserId);
        var (targetAgentId, _) = await SeedAsync(CurrentUserId);
        var run = NewRun(automationId);

        await AsAgentAsync(targetAgentId, () => RunService.ReportRunForClientAsync(run));

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == run.Id))).ShouldBe(1);
    }

    [Fact]
    public async Task Agent_of_another_owner_should_not_report_a_dispatched_step_run()
    {
        var (_, automationId) = await SeedAsync(CurrentUserId);
        var (otherAgentId, _) = await SeedAsync(Guid.NewGuid());
        var run = NewRun(automationId);

        await Should.ThrowAsync<UserFriendlyException>(
            () => AsAgentAsync(otherAgentId, () => RunService.ReportRunForClientAsync(run))
        );

        (await WithUnitOfWorkAsync(() => Runs.CountAsync(x => x.Id == run.Id))).ShouldBe(0);
    }

    private static AgentRunDto NewRun(Guid automationId) =>
        new()
        {
            Id = Guid.NewGuid(),
            AutomationId = automationId,
            StartTime = DateTime.UtcNow,
            Status = AgentRunStatus.Completed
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

    private Task<(Guid AgentId, Guid AutomationId)> SeedAsync(Guid ownerId) =>
        WithUnitOfWorkAsync(() => SeedCoreAsync(ownerId));

    private async Task<(Guid AgentId, Guid AutomationId)> SeedCoreAsync(Guid ownerId)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == ownerId))
        {
            await userRepository.InsertAsync(new IdentityUser(ownerId, $"user-{ownerId:N}", $"{ownerId:N}@test.local"), autoSave: true);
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
            UserId = ownerId,
            NodeId = node.Id
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        var automation = new Automation
        {
            UserId = ownerId,
            Name = "Nightly",
            Description = "Runs",
            Steps = [new AutomationStep { Order = 1, Name = "Run", TargetAgentId = agent.Id }]
        };

        await ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>().InsertAsync(automation, autoSave: true);

        return (agent.Id, automation.Id);
    }
}