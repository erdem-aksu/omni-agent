using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

[DisableAuditing]
public class AutomationToolCall : Entity<Guid>
{
    public Guid AutomationStepRunId { get; set; }

    public string PluginName { get; set; } = null!;

    public string FunctionName { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public TimeSpan Duration { get; set; }

    public bool Success { get; set; }

    public string? ErrorMessage { get; set; }

    public string? ArgumentsSummary { get; set; }

    public string? ResultSummary { get; set; }

    public AutomationToolCallDecision Decision { get; set; }

    public AutomationToolCall()
    {
    }

    public AutomationToolCall(Guid id) : base(id)
    {
    }
}