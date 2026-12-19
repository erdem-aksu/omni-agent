using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentContainerLogsTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string FakeLogs = "agent started\nagent failed";

    private IAgentAppService AgentService => ServiceProvider.GetRequiredService<IAgentAppService>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        services.Replace(ServiceDescriptor.Singleton<INodeContainerLogReader>(new FakeContainerLogReader()));
    }

    [Fact]
    public async Task Owner_Should_Read_Container_Logs()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var agent = await CreateAgentAsync(owner.Id, NodeKind.Docker, "container");

                using (SignIn(owner))
                {
                    (await AgentService.GetContainerLogsAsync(agent.Id)).ShouldBe(FakeLogs);
                }
            }
        );
    }

    [Theory]
    [InlineData(NodeKind.Docker)]
    [InlineData(NodeKind.LocalWorker)]
    public async Task Agent_Should_Report_The_Kind_Of_Its_Node(NodeKind nodeKind)
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var agent = await CreateAgentAsync(owner.Id, nodeKind, null);

                using (SignIn(owner))
                {
                    (await AgentService.GetAsync(agent.Id)).NodeKind.ShouldBe(nodeKind);
                }
            }
        );
    }

    [Fact]
    public async Task Other_User_Should_Not_Read_Container_Logs()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var other = await CreateUserAsync();
                var agent = await CreateAgentAsync(owner.Id, NodeKind.Docker, "container");

                using (SignIn(other))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.GetContainerLogsAsync(agent.Id));
                }
            }
        );
    }

    [Fact]
    public async Task Local_Node_Agent_Should_Be_Rejected_With_A_Friendly_Error()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var agent = await CreateAgentAsync(owner.Id, NodeKind.LocalWorker, "container");

                using (SignIn(owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(() => AgentService.GetContainerLogsAsync(agent.Id));
                }
            }
        );
    }

    [Fact]
    public async Task Agent_Without_A_Container_Should_Be_Rejected_With_A_Friendly_Error()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var agent = await CreateAgentAsync(owner.Id, NodeKind.Docker, null);

                using (SignIn(owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(() => AgentService.GetContainerLogsAsync(agent.Id));
                }
            }
        );
    }

    private IDisposable SignIn(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, user.Id.ToString()),
            new(AbpClaimTypes.UserName, user.UserName)
        };

        return GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
    }

    private Task<IdentityUser> CreateUserAsync()
    {
        var id = Guid.NewGuid();

        return ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(id, $"user-{id:N}", $"{id:N}@test.local"), autoSave: true);
    }

    private async Task<Agent> CreateAgentAsync(Guid userId, NodeKind nodeKind, string? containerId)
    {
        var node = await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(
            new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Kind = nodeKind,
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            },
            autoSave: true
        );

        return await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(
            new Agent(Guid.NewGuid())
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = AgentStatus.Error,
                UserId = userId,
                NodeId = node.Id,
                ContainerId = containerId,
                ModelConfig = new AgentModelConfig
                {
                    Type = AgentModelProviderIds.OpenAI,
                    Model = "gpt-test",
                    MaxInputTokens = 128000,
                    MaxOutputTokens = 8192,
                    Temperature = 1,
                    TopP = 1
                }
            },
            autoSave: true
        );
    }

    private sealed class FakeContainerLogReader : INodeContainerLogReader
    {
        public Task<string?> ReadAsync(Node node, Guid agentId, int tail) => Task.FromResult<string?>(FakeLogs);
    }
}