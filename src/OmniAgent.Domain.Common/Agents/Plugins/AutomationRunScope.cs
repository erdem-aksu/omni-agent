using System;

namespace OmniAgent.Agents.Plugins;

public sealed class AutomationRunScope : IDisposable
{
    private readonly Action<AutomationRunScope?> _restore;

    public Guid AutomationId { get; }

    public AutomationRunScope? Previous { get; }

    public AutomationRunTracker? Tracker { get; }

    public int? StepOrder { get; }

    public bool SideEffectOccurred { get; internal set; }

    internal AutomationRunScope(
        Guid automationId,
        AutomationRunScope? previous,
        AutomationRunTracker? tracker,
        int? stepOrder,
        Action<AutomationRunScope?> restore)
    {
        AutomationId = automationId;
        Previous = previous;
        Tracker = tracker ?? previous?.Tracker;
        StepOrder = stepOrder ?? previous?.StepOrder;
        _restore = restore;
    }

    public void Dispose() => _restore(Previous);
}