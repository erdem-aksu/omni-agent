using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace OmniAgent.Telemetry;

public static class TelemetryServiceCollectionExtensions
{
    public static IServiceCollection AddOmniAgentTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        if (string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return services;
        }

        // Semantic Kernel sources carry the model calls, including token usage.
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddSource("Microsoft.SemanticKernel*")
                .AddSource(AutomationTelemetry.SourceName)
                .AddSource("Microsoft.AspNetCore")
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter("Microsoft.SemanticKernel*")
                .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel")
                .AddHttpClientInstrumentation())
            .UseOtlpExporter();

        return services;
    }
}