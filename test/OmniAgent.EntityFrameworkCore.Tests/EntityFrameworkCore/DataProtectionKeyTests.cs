using System.Linq;
using System.Threading.Tasks;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace OmniAgent.EntityFrameworkCore;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class DataProtectionKeyTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public void Key_Should_Be_Persisted_To_The_Database()
    {
        ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(nameof(Key_Should_Be_Persisted_To_The_Database))
            .Protect("payload");

        using var scope = ServiceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OmniAgentDbContext>();

        context.DataProtectionKeys.ShouldContain(x => x.Xml != null);
    }

    [Fact]
    public async Task Key_Query_Should_Not_Be_Served_From_The_Second_Level_Cache()
    {
        using var scope = ServiceProvider.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<OmniAgentDbContext>().Database.GetDbConnection();

        var options = new DbContextOptionsBuilder<OmniAgentDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(ServiceProvider.GetRequiredService<SecondLevelCacheInterceptor>())
            .Options;

        await using var context = new OmniAgentDbContext(options);

        var cached = context.DataProtectionKeys.Select(x => x.FriendlyName).ToList();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO "DataProtectionKeys" ("FriendlyName", "Xml") VALUES ('cache-probe', '<key />')
                """;
            await command.ExecuteNonQueryAsync();
        }

        var fresh = context.DataProtectionKeys.Select(x => x.FriendlyName).ToList();

        fresh.ShouldContain("cache-probe");
        fresh.Count.ShouldBe(cached.Count + 1);
    }

    [Fact]
    public void Key_Entity_Should_Be_Excluded_From_The_Second_Level_Cache()
    {
        var settings = ServiceProvider.GetRequiredService<IOptions<EFCoreSecondLevelCacheSettings>>().Value;

        settings.SkipCacheSpecificQueriesOptions.EntityTypes.ShouldNotBeNull().ShouldContain(typeof(DataProtectionKey));
    }
}