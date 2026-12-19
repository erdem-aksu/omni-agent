using System;

namespace OmniAgent.Agents.Plugins;

public sealed class AutomationToolCallRecord
{
    public required string PluginName { get; init; }

    public required string FunctionName { get; init; }

    public int StepOrder { get; init; }

    public DateTime StartTime { get; init; } = DateTime.UtcNow;

    public TimeSpan Duration { get; set; }

    public bool Success { get; set; }

    public string? ErrorMessage { get; set; }

    public string? ArgumentsSummary { get; init; }

    public string? ResultSummary { get; set; }

    public AutomationToolCallDecision Decision { get; set; }
}