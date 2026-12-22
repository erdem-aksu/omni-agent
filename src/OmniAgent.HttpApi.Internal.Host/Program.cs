using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Elasticsearch.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OmniAgent;
using OmniAgent.ElasticSearch;
using OmniAgent.Telemetry;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.Elasticsearch;
using Volo.Abp;
using Volo.Abp.Validation;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(
    serverOptions => { serverOptions.AddServerHeader = false; }
);

builder.Host.AddAppSettingsSecretsJson()
    .UseAutofac();

builder.Host.UseSerilog(
    (context, sp, configuration) =>
    {
        configuration
            .Enrich.WithProperty("Application", "OmniAgent.HttpApi.Internal")
            .Enrich.FromLogContext();

        var logLevels = context.Configuration.GetSection("Logging:LogLevel").GetChildren();

        foreach (var logLevel in logLevels)
        {
            if (logLevel.Key == "Default")
            {
                configuration.MinimumLevel.Is(logLevel.Get<LogEventLevel>());
                continue;
            }

            configuration.MinimumLevel.Override(logLevel.Key, logLevel.Get<LogEventLevel>());
        }

        configuration.Filter.ByExcluding(e => e.Exception is AbpValidationException or UserFriendlyException);

        if (context.Configuration.GetValue<bool>("Logging:Serilog:DatabaseEnabled"))
        {
            configuration.WriteTo.EfCore(sp);
        }

        if (context.Configuration.GetValue<bool>("Logging:Serilog:ConsoleEnabled"))
        {
            configuration.WriteTo.Async(c => c.Console());
        }

        if (context.Configuration.GetValue<bool>("Logging:Serilog:FileEnabled"))
        {
            configuration.WriteTo.Async(c => c.File("Logs/logs.txt", rollingInterval: RollingInterval.Day));
        }

        if (context.Configuration.GetValue<bool>("Logging:Serilog:ElasticSearchEnabled"))
        {
            var elasticSearchOptions = sp.GetRequiredService<IOptions<ElasticSearchOptions>>().Value;
            configuration.WriteTo.Elasticsearch(
                new ElasticsearchSinkOptions(
                    elasticSearchOptions.Nodes.IsNullOrEmpty()
                        ? new SingleNodeConnectionPool(elasticSearchOptions.Node)
                        : new StaticConnectionPool(elasticSearchOptions.Nodes)
                )
                {
                    MinimumLogEventLevel = LogEventLevel.Information,
                    AutoRegisterTemplate = true,
                    AutoRegisterTemplateVersion = AutoRegisterTemplateVersion.ESv7,
                    IndexFormat = $"{elasticSearchOptions.IndexPrefix?.EnsureEndsWith('-')}log-{{0:yyyy.MM}}"
                }
            );
        }
    }
);

builder.Services.AddOmniAgentTelemetry(builder.Configuration, "omniagent-internal-api");
await builder.AddApplicationAsync<OmniAgentHttpApiInternalHostModule>();
var app = builder.Build();

app.Logger.LogInformation("Starting OmniAgent.HttpApi.Internal");

try
{
    await app.InitializeApplicationAsync();
    await app.RunAsync();
    return 0;
}
catch (Exception ex)
{
    if (ex is HostAbortedException)
    {
        throw;
    }

    app.Logger.LogCritical(ex, "Host terminated unexpectedly!");
    return 1;
}
finally
{
    // The database sink keeps retrying while the database is down, so the flush is bounded.
    await Task.WhenAny(Task.Run(Log.CloseAndFlush), Task.Delay(TimeSpan.FromSeconds(5)));
}