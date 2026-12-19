using System;

namespace OmniAgent.Agents;

public class AutomationConditionException : Exception
{
    public AutomationConditionException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}