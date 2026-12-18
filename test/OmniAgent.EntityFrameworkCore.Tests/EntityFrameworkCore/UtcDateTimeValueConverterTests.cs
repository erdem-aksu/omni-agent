using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Reflection;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.EntityFrameworkCore;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class UtcDateTimeValueConverterTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IRepository<Node, Guid> NodeRepository => ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();

    private Task<Node> InsertNodeAsync(DateTime? lastHeartbeatAtUtc) =>
        NodeRepository.InsertAsync(
            new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 1,
                LastHeartbeatAtUtc = lastHeartbeatAtUtc
            },
            autoSave: true
        );

    [Fact]
    public async Task Unspecified_Write_Should_Throw()
    {
        var exception = await Should.ThrowAsync<Exception>(
            () => WithUnitOfWorkAsync(() => InsertNodeAsync(new DateTime(2026, 12, 18, 10, 0, 0)))
        );

        var inner = exception;
        while (inner is not InvalidOperationException && inner.InnerException != null)
        {
            inner = inner.InnerException;
        }

        inner.ShouldBeOfType<InvalidOperationException>();
        inner.Message.ShouldContain($"{nameof(Node)}.{nameof(Node.LastHeartbeatAtUtc)}");
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public async Task Utc_And_Local_Writes_Should_Read_Back_As_The_Same_Utc_Instant(DateTimeKind kind)
    {
        var value = new DateTime(2026, 12, 18, 10, 0, 0, kind);
        var node = await WithUnitOfWorkAsync(() => InsertNodeAsync(value));

        var stored = await WithUnitOfWorkAsync(() => NodeRepository.GetAsync(node.Id));

        stored.LastHeartbeatAtUtc!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        stored.LastHeartbeatAtUtc.Value.Ticks.ShouldBe(value.ToUniversalTime().Ticks);
    }

    [Fact]
    public async Task Query_Against_Clock_Now_Should_Work()
    {
        var now = ServiceProvider.GetRequiredService<IClock>().Now;
        var past = await WithUnitOfWorkAsync(() => InsertNodeAsync(now.AddHours(-1)));
        var future = await WithUnitOfWorkAsync(() => InsertNodeAsync(now.AddHours(1)));

        var ids = await WithUnitOfWorkAsync(
            async () => (await NodeRepository.GetListAsync(x => x.LastHeartbeatAtUtc < now)).Select(x => x.Id).ToList()
        );

        ids.ShouldContain(past.Id);
        ids.ShouldNotContain(future.Id);
    }

    [Fact]
    public async Task Every_DateTime_Property_Should_Use_The_Utc_Converter()
    {
        var model = await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IDbContextProvider<OmniAgentDbContext>>().GetDbContextAsync()).Model
        );

        var missing = model.GetEntityTypes()
            .Where(entityType => !entityType.IsOwned()
                && !entityType.ClrType.IsDefined(typeof(DisableDateTimeNormalizationAttribute), true))
            .SelectMany(
                entityType => entityType.GetDeclaredProperties()
                    .Where(property => property.PropertyInfo != null
                        && (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                        && ReflectionHelper.GetSingleAttributeOfMemberOrDeclaringTypeOrDefault<DisableDateTimeNormalizationAttribute>(property.PropertyInfo) == null
                        && property.GetValueConverter() is not (UtcDateTimeValueConverter or UtcNullableDateTimeValueConverter))
                    .Select(property => $"{entityType.DisplayName()}.{property.Name}")
            )
            .ToList();

        missing.ShouldBeEmpty();
    }
}