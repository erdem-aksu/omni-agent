using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Nodes;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class LocalNodeSeedTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IRepository<Node, Guid> NodeRepository => ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();

    [Fact]
    public async Task Should_Add_One_Local_Node_And_Not_Restore_A_Deleted_One()
    {
        await WithUnitOfWorkAsync(async () => await NodeRepository.HardDeleteAsync(x => true));

        await SeedAsync(enabled: true);
        await SeedAsync(enabled: true);

        var node = (await NodeRepository.GetListAsync()).ShouldHaveSingleItem();
        node.Kind.ShouldBe(NodeKind.LocalWorker);

        await WithUnitOfWorkAsync(async () => await NodeRepository.DeleteAsync(node.Id));
        await SeedAsync(enabled: true);

        (await NodeRepository.GetCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Add_A_Node_When_The_Server_Cannot_Start_Workers()
    {
        await WithUnitOfWorkAsync(async () => await NodeRepository.HardDeleteAsync(x => true));

        await SeedAsync(enabled: false);

        (await NodeRepository.GetCountAsync()).ShouldBe(0);
    }

    private async Task SeedAsync(bool enabled)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["LocalAgentLauncher:Enabled"] = enabled.ToString(),
                    ["LocalAgentLauncher:ExecutablePath"] = typeof(LocalNodeSeedTests).Assembly.Location
                }
            )
            .Build();

        using var launcher = new LocalAgentLauncher(
            configuration,
            NullLogger<LocalAgentLauncher>.Instance,
            ServiceProvider.GetRequiredService<IStringEncryptionService>()
        );

        var contributor = new LocalNodeSeedContributor(
            NodeRepository,
            launcher,
            ServiceProvider.GetRequiredService<IDataFilter<ISoftDelete>>(),
            ServiceProvider.GetRequiredService<IGuidGenerator>()
        );

        await WithUnitOfWorkAsync(async () => await contributor.SeedAsync(new DataSeedContext()));
    }
}