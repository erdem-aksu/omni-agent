using System;

namespace OmniAgent.Agents.Plugins;

public class AutomationBudgetExceededException : InvalidOperationException
{
    public AutomationBudgetExceededException(string message) : base(message)
    {
    }
}