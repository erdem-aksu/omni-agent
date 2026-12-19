using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.EntityFrameworkCore;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class EFCacheServiceProviderTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly EFCachePolicy Policy = new EFCachePolicy().Timeout(TimeSpan.FromMinutes(5));

    private readonly string _table = $"EF:Table{Guid.NewGuid():N}";

    private IEFCacheServiceProvider Cache => ServiceProvider.GetRequiredService<IEFCacheServiceProvider>();

    [Fact]
    public void Cached_Result_Should_Be_Returned_Until_Its_Table_Is_Written()
    {
        var key = CreateKey("query");

        Cache.GetValue(key, Policy).ShouldBeNull();
        Cache.InsertValue(key, new EFCachedData { NonQuery = 7 }, Policy);

        Cache.GetValue(key, Policy)!.NonQuery.ShouldBe(7);

        Cache.InvalidateCacheDependencies(CreateKey("write"));

        Cache.GetValue(key, Policy).ShouldBeNull();
    }

    [Fact]
    public void Result_Of_A_Query_That_Started_Before_A_Write_Should_Not_Survive_It()
    {
        var key = CreateKey("query");

        Cache.GetValue(key, Policy).ShouldBeNull();
        Cache.InvalidateCacheDependencies(CreateKey("write"));
        Cache.InsertValue(CreateKey("query"), new EFCachedData { NonQuery = 1 }, Policy);

        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
    }

    [Fact]
    public void Writing_A_Table_Should_Not_Drop_Results_Of_Other_Tables()
    {
        var other = new EFCacheKey(new HashSet<string> { $"{_table}Other" }) { KeyHash = "other" };

        Cache.GetValue(other, Policy);
        Cache.InsertValue(other, new EFCachedData { NonQuery = 3 }, Policy);

        Cache.InvalidateCacheDependencies(CreateKey("write"));

        Cache.GetValue(other, Policy)!.NonQuery.ShouldBe(3);
    }

    [Fact]
    public async Task Concurrent_Queries_Should_All_Be_Dropped_By_One_Write()
    {
        var keys = Enumerable.Range(0, 100).Select(x => CreateKey($"query-{x}")).ToList();

        await Task.WhenAll(
            keys.Select(
                key => Task.Run(
                    () =>
                    {
                        Cache.GetValue(key, Policy);
                        Cache.InsertValue(key, new EFCachedData { NonQuery = 1 }, Policy);
                    }
                )
            )
        );

        keys.ShouldAllBe(x => Cache.GetValue(x, Policy) != null);

        Cache.InvalidateCacheDependencies(CreateKey("write"));

        keys.ShouldAllBe(x => Cache.GetValue(x, Policy) == null);
    }

    [Fact]
    public void Older_Identical_Query_Finishing_First_Should_Not_Be_Cached_As_Current()
    {
        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
        Cache.InvalidateCacheDependencies(CreateKey("write"));
        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();

        Cache.InsertValue(CreateKey("query"), new EFCachedData { NonQuery = 1 }, Policy);

        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
    }

    [Fact]
    public void Older_Identical_Query_Finishing_Last_Should_Not_Be_Cached_As_Current()
    {
        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
        Cache.InvalidateCacheDependencies(CreateKey("write"));
        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();

        Cache.InsertValue(CreateKey("query"), new EFCachedData { NonQuery = 2 }, Policy);
        Cache.InsertValue(CreateKey("query"), new EFCachedData { NonQuery = 1 }, Policy);

        (Cache.GetValue(CreateKey("query"), Policy)?.NonQuery).ShouldNotBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Result_Cached_Before_The_Unit_Of_Work_Ended_Should_Not_Survive_It(bool complete)
    {
        using (var unitOfWork = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            Cache.InvalidateCacheDependencies(CreateKey("write"));

            Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
            Cache.InsertValue(CreateKey("query"), new EFCachedData { NonQuery = 1 }, Policy);
            Cache.GetValue(CreateKey("query"), Policy).ShouldNotBeNull();

            if (complete)
            {
                await unitOfWork.CompleteAsync();
            }
        }

        Cache.GetValue(CreateKey("query"), Policy).ShouldBeNull();
    }

    private EFCacheKey CreateKey(string hash) => new(new HashSet<string> { _table }) { KeyHash = $"{_table}:{hash}" };
}