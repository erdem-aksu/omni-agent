using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AutomationToolCallDto
{
    public Guid Id { get; set; }

    public string PluginName { get; set; } = null!;

    public string FunctionName { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public TimeSpan Duration { get; set; }

    public bool Success { get; set; }

    [DisableAuditing]
    public string? ErrorMessage { get; set; }

    [DisableAuditing]
    public string? ArgumentsSummary { get; set; }

    [DisableAuditing]
    public string? ResultSummary { get; set; }

    public AutomationToolCallDecision Decision { get; set; }
}