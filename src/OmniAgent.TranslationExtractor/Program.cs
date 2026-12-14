using System;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OmniAgent.TranslationExtractor;
using Serilog;
using Serilog.Events;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateDefaultBuilder(args);

builder.AddAppSettingsSecretsJson();

builder.UseAutofac();

builder.UseSerilog(
    (context, _, configuration) =>
    {
        configuration
            .Enrich.WithProperty("Application", "OmniAgent.Agent")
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

        if (context.Configuration.GetValue<bool>("Logging:Serilog:ConsoleEnabled"))
        {
            configuration.WriteTo.Async(c => c.Console());
        }

        if (context.Configuration.GetValue<bool>("Logging:Serilog:FileEnabled"))
        {
            configuration.WriteTo.Async(c => c.File("Logs/logs.txt", rollingInterval: RollingInterval.Day));
        }
    }
);

builder.ConfigureServices(
    services =>
    {
        services.AddHostedService<TranslationExtractorHostedService>();
        services.AddApplication<TranslationExtractorModule>();
    }
);

try
{
    Log.Information("Starting OmniAgent.TranslationExtractor");

    var host = builder.Build();

    await host.InitializeAsync();

    await host.RunAsync();

    return 0;
}
catch (Exception ex)
{
    if (ex is HostAbortedException)
    {
        throw;
    }

    Log.Fatal(ex, "Host terminated unexpectedly!");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}