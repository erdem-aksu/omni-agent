using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;
using Xunit;

namespace OmniAgent.Sharing;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class ResourceShareAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IResourceShareAppService ShareService => GetRequiredService<IResourceShareAppService>();

    [Fact]
    public async Task Grant_Should_Save_A_Valid_Share()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    var share = await ShareService.GrantAsync(
                        Grant(scenario, ResourceCapability.View | ResourceCapability.Run, DateTime.UtcNow.AddDays(1))
                    );

                    share.Id.ShouldNotBe(Guid.Empty);
                    share.Capabilities.ShouldBe(ResourceCapability.View | ResourceCapability.Run);

                    var shares = await ShareService.GetListAsync(
                        new ResourceShareListRequestDto { ResourceType = ResourceType.Agent, ResourceId = scenario.AgentId }
                    );

                    shares.ShouldHaveSingleItem().Id.ShouldBe(share.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Grant_Should_Reject_An_Unknown_Capability()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => ShareService.GrantAsync(Grant(scenario, (ResourceCapability)128))
                    );
                }
            }
        );
    }

    [Theory]
    [InlineData(GranteeType.Role)]
    [InlineData(GranteeType.User)]
    public async Task Grant_Should_Reject_An_Unknown_Grantee(GranteeType granteeType)
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(
                        () => ShareService.GrantAsync(
                            Grant(scenario, ResourceCapability.View, granteeType: granteeType, granteeId: Guid.NewGuid())
                        )
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Grant_Should_Reject_A_Past_Expiry()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => ShareService.GrantAsync(
                            Grant(scenario, ResourceCapability.View, DateTime.UtcNow.AddMinutes(-1))
                        )
                    );
                }
            }
        );
    }

    private static ResourceShareGrantDto Grant(
        Scenario scenario,
        ResourceCapability capabilities,
        DateTime? expiresAt = null,
        GranteeType granteeType = GranteeType.Role,
        Guid? granteeId = null) => new()
    {
        ResourceType = ResourceType.Agent,
        ResourceId = scenario.AgentId,
        GranteeType = granteeType,
        GranteeId = granteeId ?? scenario.RoleId,
        Capabilities = capabilities,
        ExpiresAt = expiresAt
    };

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

    private Task<TEntity> InsertAsync<TEntity>(TEntity entity) where TEntity : class, IEntity<Guid> =>
        GetRequiredService<IRepository<TEntity, Guid>>().InsertAsync(entity, autoSave: true);

    private async Task<Scenario> CreateScenarioAsync()
    {
        var role = await InsertAsync(new IdentityRole(Guid.NewGuid(), $"team-{Guid.NewGuid():N}"));
        var owner = await InsertAsync(
            new IdentityUser(Guid.NewGuid(), $"user-{Guid.NewGuid():N}", $"{Guid.NewGuid():N}@test.local")
        );
        var node = await InsertAsync(
            new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            }
        );
        var agent = await InsertAsync(
            new Agent
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = AgentStatus.Running,
                UserId = owner.Id,
                NodeId = node.Id,
                ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
            }
        );

        return new Scenario(owner, agent.Id, role.Id);
    }

    private sealed record Scenario(IdentityUser Owner, Guid AgentId, Guid RoleId);
}