using System;
using System.Threading;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins;

public static class AgentRunContext
{
    private static readonly AsyncLocal<AgentRunScope?> Current = new();

    private static readonly AsyncLocal<AutomationToolCallRecord?> CurrentToolCall = new();

    public static Guid? CurrentAutomationId => Current.Value?.AutomationId;

    public static AgentRunTracker? Tracker => Current.Value?.Tracker;

    public static int? StepOrder => Current.Value?.StepOrder;

    public static Guid? OwnerUserId => Current.Value?.OwnerUserId;

    public static AgentRunScope Begin(Guid automationId, AgentRunTracker? tracker = null, int? stepOrder = null, Guid? ownerUserId = null)
    {
        var scope = new AgentRunScope(automationId, Current.Value, tracker, stepOrder, ownerUserId, previous => Current.Value = previous);
        Current.Value = scope;

        return scope;
    }

    public static void MarkSideEffect()
    {
        for (var scope = Current.Value; scope != null; scope = scope.Previous)
        {
            scope.MarkSideEffect();
        }
    }

    public static void MarkSideEffectReplayable()
    {
        var automationId = Current.Value?.AutomationId;

        for (var scope = Current.Value; scope != null && scope.AutomationId == automationId; scope = scope.Previous)
        {
            scope.MarkSideEffectReplayable();
        }
    }

    public static IDisposable BeginToolCall(AutomationToolCallRecord call)
    {
        var previous = CurrentToolCall.Value;
        CurrentToolCall.Value = call;

        return new DisposeAction(() => CurrentToolCall.Value = previous);
    }

    public static void SetToolDecision(AutomationToolCallDecision decision)
    {
        if (CurrentToolCall.Value is { } call)
        {
            call.Decision = decision;
        }
    }

    public static void RecordModelRequest(long tokens) => Tracker?.RecordModelRequest(tokens);

    public static void ThrowIfBudgetExceeded() => Tracker?.ThrowIfExceeded();
}