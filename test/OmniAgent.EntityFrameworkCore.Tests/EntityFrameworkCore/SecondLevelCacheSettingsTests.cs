using System;
using System.Data.Common;
using System.Threading;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniAgent.EntityFrameworkCore.Cache;
using Shouldly;
using Xunit;

namespace OmniAgent.EntityFrameworkCore;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class SecondLevelCacheSettingsTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public void The_current_time_processor_should_replace_the_default_one()
    {
        ServiceProvider.GetRequiredService<IDbCommandIgnoreCachingProcessor>()
            .ShouldBeOfType<CurrentTimeQueryIgnoreCachingProcessor>();
    }

    [Fact]
    public void A_read_parameterized_with_the_current_time_should_not_be_cached()
    {
        var (processor, context, command) = CreateCommand(
            """SELECT "a"."Id" FROM "AutomationStepRuns" AS "a" WHERE "a"."NextAttemptTime" <= @value"""
        );

        AddParameter(command, "@value", DateTime.UtcNow);

        processor.ShouldSkipProcessing(command, context, CancellationToken.None).ShouldSkipProcessing.ShouldBeTrue();
    }

    [Fact]
    public void A_read_parameterized_with_a_stable_value_should_be_cached()
    {
        var (processor, context, command) = CreateCommand(
            """SELECT "a"."Id" FROM "AutomationStepRuns" AS "a" WHERE "a"."Id" = @value"""
        );

        AddParameter(command, "@value", Guid.NewGuid());

        processor.ShouldSkipProcessing(command, context, CancellationToken.None).ShouldSkipProcessing.ShouldBeFalse();
    }

    [Fact]
    public void A_write_parameterized_with_the_current_time_should_keep_its_invalidation()
    {
        var (processor, context, command) = CreateCommand(
            """UPDATE "AutomationStepRuns" SET "NextAttemptTime" = @value WHERE "Id" = @id"""
        );

        AddParameter(command, "@value", DateTime.UtcNow);
        AddParameter(command, "@id", Guid.NewGuid());

        processor.ShouldSkipProcessing(command, context, CancellationToken.None).ShouldSkipProcessing.ShouldBeFalse();
    }

    [Fact]
    public void The_migrations_history_should_not_be_cached()
    {
        var settings = ServiceProvider.GetRequiredService<IOptions<EFCoreSecondLevelCacheSettings>>().Value;
        var skip = settings.SkipCachingCommands;

        skip.ShouldNotBeNull();
        skip!("SELECT * FROM \"__EFMigrationsHistory\"").ShouldBeTrue();
    }

    private (IDbCommandIgnoreCachingProcessor Processor, OmniAgentDbContext Context, DbCommand Command) CreateCommand(
        string commandText)
    {
        var processor = ServiceProvider.GetRequiredService<IDbCommandIgnoreCachingProcessor>();
        var context = ServiceProvider.GetRequiredService<OmniAgentDbContext>();
        var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = commandText;

        return (processor, context, command);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}