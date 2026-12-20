using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace OmniAgent.Sharing;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class ResourceShareTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task Should_Persist_And_Read_A_Share()
    {
        var shareId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var granteeId = Guid.NewGuid();
        var expiresAt = DateTime.UtcNow.AddDays(1);

        await WithUnitOfWorkAsync(
            async () =>
            {
                await GetRequiredService<IRepository<ResourceShare, Guid>>().InsertAsync(
                    new ResourceShare(shareId)
                    {
                        ResourceType = ResourceType.Agent,
                        ResourceId = resourceId,
                        GranteeType = GranteeType.User,
                        GranteeId = granteeId,
                        Capabilities = ResourceCapability.View | ResourceCapability.Run,
                        ExpiresAt = expiresAt
                    }
                );
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var share = await GetRequiredService<IRepository<ResourceShare, Guid>>().GetAsync(shareId);

                share.ResourceType.ShouldBe(ResourceType.Agent);
                share.ResourceId.ShouldBe(resourceId);
                share.GranteeType.ShouldBe(GranteeType.User);
                share.GranteeId.ShouldBe(granteeId);
                share.Capabilities.ShouldBe(ResourceCapability.View | ResourceCapability.Run);
                share.ExpiresAt.ShouldBe(expiresAt);
                share.CreationTime.ShouldNotBe(default);
            }
        );
    }

    [Fact]
    public async Task Should_Enforce_The_Unique_Grantee_Index()
    {
        var resourceId = Guid.NewGuid();
        var granteeId = Guid.NewGuid();

        await WithUnitOfWorkAsync(
            async () =>
            {
                await GetRequiredService<IRepository<ResourceShare, Guid>>().InsertAsync(
                    new ResourceShare(Guid.NewGuid())
                    {
                        ResourceType = ResourceType.Agent,
                        ResourceId = resourceId,
                        GranteeType = GranteeType.Role,
                        GranteeId = granteeId,
                        Capabilities = ResourceCapability.View
                    }
                );
            }
        );

        await Should.ThrowAsync<DbUpdateException>(
            () => WithUnitOfWorkAsync(
                async () =>
                {
                    await GetRequiredService<IRepository<ResourceShare, Guid>>().InsertAsync(
                        new ResourceShare(Guid.NewGuid())
                        {
                            ResourceType = ResourceType.Agent,
                            ResourceId = resourceId,
                            GranteeType = GranteeType.Role,
                            GranteeId = granteeId,
                            Capabilities = ResourceCapability.Run
                        }
                    );
                }
            )
        );
    }
}