using System;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public static class AutomationRunContext
{
    private static readonly AsyncLocal<Guid?> CurrentAutomation = new();

    public static Guid? CurrentAutomationId => CurrentAutomation.Value;

    public static IDisposable Begin(Guid automationId)
    {
        var previous = CurrentAutomation.Value;
        CurrentAutomation.Value = automationId;

        return new Scope(previous);
    }

    private sealed class Scope(Guid? previous) : IDisposable
    {
        public void Dispose() => CurrentAutomation.Value = previous;
    }
}