using System;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public static class AutomationRunContext
{
    private static readonly AsyncLocal<AutomationRunScope?> Current = new();

    public static Guid? CurrentAutomationId => Current.Value?.AutomationId;

    public static AutomationRunScope Begin(Guid automationId)
    {
        var scope = new AutomationRunScope(automationId, Current.Value, previous => Current.Value = previous);
        Current.Value = scope;

        return scope;
    }

    public static void MarkSideEffect()
    {
        for (var scope = Current.Value; scope != null; scope = scope.Previous)
        {
            scope.SideEffectOccurred = true;
        }
    }
}