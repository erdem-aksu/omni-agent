using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OmniAgent;
using OmniAgent.Telemetry;
using Serilog;
using Serilog.Events;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

var builder = Host.CreateDefaultBuilder(args);

if (Array.IndexOf(args, "--as-service") >= 0 ||
    string.Equals(Environment.GetEnvironmentVariable("OMNIAGENT_RUN_AS_SERVICE"), "1", StringComparison.Ordinal))
{
    builder.ConfigureServices(
        services => { services.AddWindowsService(options => options.ServiceName = "OmniAgent Agent"); }
    );
}

builder.AddAppSettingsSecretsJson();
builder.ConfigureServices((context, services) => services.AddOmniAgentTelemetry(context.Configuration, "omniagent-agent"));

// Secrets json is registered after environment variables, so explicitly
// re-apply launcher-provided values on top of it.
builder.ConfigureAppConfiguration((_, configuration) =>
{
    var overrides = new Dictionary<string, string?>();

    foreach (var key in new[]
             {
                 "Agent:Id",
                 "Agent:Name",
                 "Agent:Version",
                 "Agent:NodeToken",
                 "Agent:NodeRegistrationToken",
                 "Agent:NodeTokenFile",
                 "Agent:NodeName",
                 "Agent:ClientToken",
                 "RemoteServices:Default:BaseUrl",
                 "IdentityClients:Default:Authority",
                 "IdentityClients:Default:ClientSecret",
                 "IdentityClients:Web:Authority",
                 "IdentityClients:Web:ClientSecret",
                 "App:WebUrl"
             })
    {
        var value = Environment.GetEnvironmentVariable(key.Replace(":", "__"));
        if (!string.IsNullOrWhiteSpace(value))
        {
            overrides[key] = value;
        }
    }

    foreach (var argument in args)
    {
        if (argument.StartsWith("--agent-id=", StringComparison.OrdinalIgnoreCase))
        {
            overrides["Agent:Id"] = argument["--agent-id=".Length..];
        }
    }

    var agentIdIndex = Array.IndexOf(args, "--agent-id");
    if (agentIdIndex >= 0 && agentIdIndex + 1 < args.Length)
    {
        overrides["Agent:Id"] = args[agentIdIndex + 1];
    }

    if (overrides.Count > 0)
    {
        configuration.AddInMemoryCollection(overrides);
    }
});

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
    services => { services.AddApplication<OmniAgentAgentModule>(); }
);

try
{
    Log.Information("Starting OmniAgent.Agent");

    var host = builder.Build();

    await host.InitializeAsync();

    await host.RunAsync();

    return Environment.ExitCode;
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