using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Providers;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentModelProviderAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IAgentModelProviderAppService AgentModelProviderAppService =>
        ServiceProvider.GetRequiredService<IAgentModelProviderAppService>();

    private static AgentModelProviderUpsertDto CreateZenLikeDto(string slug) =>
        new()
        {
            Slug = slug,
            DisplayName = "Zen Test",
            ProtocolKind = AgentModelProtocolIds.OpenAICompatible,
            DefaultEndpoint = "https://example.com/v1",
            Modalities = AgentModelModality.Language | AgentModelModality.Embedding
        };

    [Fact]
    public async Task Create_And_List_Should_Include_Db_Provider()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var slug = $"zen-test-{Guid.NewGuid():N}"[..20];

            var created = await AgentModelProviderAppService.UpsertAsync(CreateZenLikeDto(slug));

            created.Id.ShouldBe(slug);
            created.IsDbDefined.ShouldBeTrue();
            created.ProtocolKind.ShouldBe(AgentModelProtocolIds.OpenAICompatible);

            var page = await AgentModelProviderAppService.GetPagedListAsync(new PagedListRequestDto { Search = slug.ToUpperInvariant() });

            page.Items.ShouldContain(x => x.Id == slug && x.IsDbDefined);
            page.Items.ShouldNotContain(x => !x.IsDbDefined);

            var builtIn = await AgentModelProviderAppService.GetBuiltInListAsync(null);

            builtIn.ShouldContain(x => x.Id == AgentModelProviderIds.OpenAI && !x.IsDbDefined);
            builtIn.ShouldNotContain(x => x.Id == slug);

            var validator = ServiceProvider.GetRequiredService<AgentModelProviderValidator>();
            await validator.ValidateAsync(slug, null, null, null, slug);

            await AgentModelProviderAppService.DeleteAsync(created.EntityId!.Value);

            var afterDelete = await AgentModelProviderAppService.GetPagedListAsync(new PagedListRequestDto { Search = slug });
            afterDelete.TotalCount.ShouldBe(0);

            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await validator.ValidateAsync(slug, null, null, null, null)
            );
        });
    }

    [Fact]
    public async Task Create_With_Compiled_Slug_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await AgentModelProviderAppService.UpsertAsync(CreateZenLikeDto(AgentModelProviderIds.OpenAI))
            );
        });
    }

    [Fact]
    public async Task Create_With_Duplicate_Slug_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var slug = $"dup-test-{Guid.NewGuid():N}"[..20];

            await AgentModelProviderAppService.UpsertAsync(CreateZenLikeDto(slug));

            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await AgentModelProviderAppService.UpsertAsync(CreateZenLikeDto(slug))
            );
        });
    }

    [Fact]
    public async Task Create_With_Invalid_Protocol_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var dto = CreateZenLikeDto($"bad-proto-{Guid.NewGuid():N}"[..20]);
            dto.ProtocolKind = "unknown-protocol";

            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await AgentModelProviderAppService.UpsertAsync(dto)
            );
        });
    }

    [Fact]
    public async Task Create_With_Unsupported_Modality_For_Protocol_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var dto = CreateZenLikeDto($"bad-mod-{Guid.NewGuid():N}"[..18]);
            dto.ProtocolKind = AgentModelProtocolIds.Anthropic;
            dto.Modalities = AgentModelModality.Image;

            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await AgentModelProviderAppService.UpsertAsync(dto)
            );
        });
    }
}