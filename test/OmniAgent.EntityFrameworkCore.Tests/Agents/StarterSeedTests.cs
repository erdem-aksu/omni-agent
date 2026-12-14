using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Seeding;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class StarterSeedTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task Empty_Database_Should_Be_Seeded_In_One_Unit_Of_Work()
    {
        var automationRepository = ServiceProvider.GetRequiredService<IRepository<LibraryAutomation, Guid>>();
        var categoryRepository = ServiceProvider.GetRequiredService<IRepository<LibraryAutomationCategory, Guid>>();

        await WithUnitOfWorkAsync(
            async () =>
            {
                await automationRepository.HardDeleteAsync(x => true);
                await categoryRepository.HardDeleteAsync(x => true);
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var context = new DataSeedContext();
                await ServiceProvider.GetRequiredService<LibraryAutomationCategorySeedContributor>().SeedAsync(context);
                await ServiceProvider.GetRequiredService<StarterLibraryAutomationSeedContributor>().SeedAsync(context);
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var categories = await categoryRepository.GetListAsync();
                var automations = await automationRepository.GetListAsync();

                categories.Count.ShouldBe(7);
                automations.ShouldNotBeEmpty();
                automations.ShouldAllBe(x => categories.Any(c => c.Id == x.CategoryId));
            }
        );
    }

    [Fact]
    public async Task Deleted_Starter_Should_Not_Be_Restored()
    {
        var automationRepository = ServiceProvider.GetRequiredService<IRepository<LibraryAutomation, Guid>>();
        var seed = () => WithUnitOfWorkAsync(
            async () => await ServiceProvider.GetRequiredService<StarterLibraryAutomationSeedContributor>().SeedAsync(new DataSeedContext())
        );

        await WithUnitOfWorkAsync(async () => await automationRepository.HardDeleteAsync(x => true));
        await seed();

        var starters = await automationRepository.GetListAsync();
        await WithUnitOfWorkAsync(async () => await automationRepository.DeleteAsync(starters[0].Id));
        await seed();

        (await automationRepository.GetCountAsync()).ShouldBe(starters.Count - 1);
    }
}