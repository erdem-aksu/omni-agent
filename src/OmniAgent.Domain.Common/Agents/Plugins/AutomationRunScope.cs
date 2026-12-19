using System;

namespace OmniAgent.Agents.Plugins;

public sealed class AutomationRunScope : IDisposable
{
    private readonly Action<AutomationRunScope?> _restore;

    public Guid AutomationId { get; }

    public AutomationRunScope? Previous { get; }

    public bool SideEffectOccurred { get; internal set; }

    internal AutomationRunScope(Guid automationId, AutomationRunScope? previous, Action<AutomationRunScope?> restore)
    {
        AutomationId = automationId;
        Previous = previous;
        _restore = restore;
    }

    public void Dispose() => _restore(Previous);
}