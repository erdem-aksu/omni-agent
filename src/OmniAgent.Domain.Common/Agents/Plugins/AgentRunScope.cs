using System;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public sealed class AgentRunScope : IDisposable
{
    private readonly Action<AgentRunScope?> _restore;

    private int _sideEffectCount;
    private int _replayableSideEffectCount;

    public Guid AutomationId { get; }

    public AgentRunScope? Previous { get; }

    public AgentRunTracker? Tracker { get; }

    public int? StepOrder { get; }

    public Guid? OwnerUserId { get; }

    public bool SideEffectOccurred => Volatile.Read(ref _sideEffectCount) > 0;

    public bool SideEffectsReplayable
    {
        get
        {
            var count = Volatile.Read(ref _sideEffectCount);

            return count > 0 && Volatile.Read(ref _replayableSideEffectCount) >= count;
        }
    }

    internal AgentRunScope(
        Guid automationId,
        AgentRunScope? previous,
        AgentRunTracker? tracker,
        int? stepOrder,
        Guid? ownerUserId,
        Action<AgentRunScope?> restore)
    {
        AutomationId = automationId;
        Previous = previous;
        Tracker = tracker ?? previous?.Tracker;
        StepOrder = stepOrder ?? previous?.StepOrder;
        OwnerUserId = ownerUserId ?? previous?.OwnerUserId;
        _restore = restore;
    }

    internal void MarkSideEffect() => Interlocked.Increment(ref _sideEffectCount);

    internal void MarkSideEffectReplayable() =>
        Interlocked.Increment(ref _replayableSideEffectCount);

    public void Dispose() => _restore(Previous);
}