using System;

namespace OmniAgent.Agents;

public class AutomationStepResumeData
{
    public int Order { get; set; }

    public bool Success { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public TimeSpan Duration { get; set; }

    public int RetryCount { get; set; }

    public bool SideEffectCompleted { get; set; }
}