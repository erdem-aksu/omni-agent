using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

public class AgentAuditLogAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private static readonly PermissionGrant SharedGrant = new();

    private readonly PermissionGrant _grant = SharedGrant;

    private IAgentLogAppService AgentLogService => ServiceProvider.GetRequiredService<IAgentLogAppService>();

    private async Task<Agent> CreateAgentAsync(Guid userId)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == userId))
        {
            await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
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
            UserId = userId,
            NodeId = node.Id
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return agent;
    }

    private Task<AgentLog> CreateLogAsync(Guid agentId, string message) =>
        ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>()
            .InsertAsync(new AgentLog(Guid.NewGuid()) { AgentId = agentId, Message = message }, autoSave: true);

    public AgentAuditLogAppServiceTests() => _grant.ViewAllAudit = false;

    protected override void AfterAddApplication(IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationService>(provider => new ViewAllAuditAuthorizationService(provider, SharedGrant)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Audit_Logs_Should_Be_Restricted_To_Owned_Agents_Without_ViewAllAudit(bool canViewAll)
    {
        _grant.ViewAllAudit = canViewAll;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var owned = await CreateAgentAsync(CurrentUserId);
                var other = await CreateAgentAsync(Guid.NewGuid());

                var ownedLog = await CreateLogAsync(owned.Id, $"{AgentLogAuditPrefix.Value} Tool Owned.Run");
                await CreateLogAsync(owned.Id, "Not an audit entry");
                var otherLog = await CreateLogAsync(other.Id, $"{AgentLogAuditPrefix.Value} Tool Other.Run");

                var result = await AgentLogService.GetAuditLogsPagedListAsync(new AgentAuditLogRequestDto { Text = "tool" });
                var foreign = await AgentLogService.GetAuditLogsPagedListAsync(new AgentAuditLogRequestDto { AgentId = other.Id });
                var agents = await AgentLogService.GetAuditLogAgentsAsync();

                result.Data.ShouldContain(x => x.Id == ownedLog.Id && x.AgentName == owned.Name);
                result.Data.Any(x => x.Id == otherLog.Id).ShouldBe(canViewAll);
                result.Total.ShouldBe(canViewAll ? 2 : 1);
                foreign.Total.ShouldBe(canViewAll ? 1 : 0);
                agents.Any(x => x.Id == other.Id).ShouldBe(canViewAll);

                var agentTab = await AgentLogService.GetLogsGridPagedListAsync(other.Id, new GridPagedResultRequestDto());

                agentTab.Data.Any(x => x.Id == otherLog.Id).ShouldBe(canViewAll);
            }
        );
    }

    [Fact]
    public async Task Log_Date_Filters_Should_Accept_Utc_And_Reject_Offsetless_Values()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var agent = await CreateAgentAsync(CurrentUserId);
                var log = await CreateLogAsync(agent.Id, "Dated entry");

                var result = await AgentLogService.GetLogsGridPagedListAsync(
                    agent.Id,
                    CreationTimeFilter(log.CreationTime.AddMinutes(-1).ToString("O", CultureInfo.InvariantCulture))
                );

                result.Data.ShouldContain(x => x.Id == log.Id);
                await Should.ThrowAsync<ArgumentException>(
                    () => AgentLogService.GetLogsGridPagedListAsync(agent.Id, CreationTimeFilter("2026-12-18T09:00:00"))
                );
            }
        );
    }

    private static GridPagedResultRequestDto CreationTimeFilter(string value) => new()
    {
        Filters =
        [
            new GridPagedResultRequestDto.GridFilterDescriptor
            {
                Property = nameof(AgentLogDto.CreationTime),
                FilterOperator = GridPagedResultRequestDto.GridFilterOperator.GreaterThanOrEquals,
                FilterValue = value
            }
        ]
    };

    private sealed class PermissionGrant
    {
        public bool ViewAllAudit { get; set; }
    }

    private sealed class ViewAllAuditAuthorizationService : IAbpAuthorizationService
    {
        private readonly PermissionGrant _grant;

        public ViewAllAuditAuthorizationService(IServiceProvider serviceProvider, PermissionGrant grant)
        {
            ServiceProvider = serviceProvider;
            _grant = grant;
        }

        public IServiceProvider ServiceProvider { get; }

        public ClaimsPrincipal CurrentPrincipal => ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>().Principal;

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(AuthorizationResult.Success());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(
                policyName != OmniAgentPermissions.Agents.ViewAllAudit || _grant.ViewAllAudit
                    ? AuthorizationResult.Success()
                    : AuthorizationResult.Failed()
            );
    }
}