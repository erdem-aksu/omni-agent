using System;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public sealed class AutomationRunScope : IDisposable
{
    private readonly Action<AutomationRunScope?> _restore;

    private int _sideEffectCount;
    private int _replayableSideEffectCount;

    public Guid AutomationId { get; }

    public AutomationRunScope? Previous { get; }

    public AutomationRunTracker? Tracker { get; }

    public int? StepOrder { get; }

    public bool SideEffectOccurred => Volatile.Read(ref _sideEffectCount) > 0;

    public bool SideEffectsReplayable
    {
        get
        {
            var count = Volatile.Read(ref _sideEffectCount);

            return count > 0 && Volatile.Read(ref _replayableSideEffectCount) >= count;
        }
    }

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

    internal void MarkSideEffect() => Interlocked.Increment(ref _sideEffectCount);

    internal void MarkSideEffectReplayable() =>
        Interlocked.Increment(ref _replayableSideEffectCount);

    public void Dispose() => _restore(Previous);
}