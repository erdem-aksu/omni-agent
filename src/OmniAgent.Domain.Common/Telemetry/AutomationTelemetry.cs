using System.Diagnostics;

namespace OmniAgent.Telemetry;

public static class AutomationTelemetry
{
    public const string SourceName = "OmniAgent.Automation";

    public static readonly ActivitySource Source = new(SourceName);
}