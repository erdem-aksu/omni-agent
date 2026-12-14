using System;

namespace OmniAgent.Agents;

/// <summary>
/// The message is a localization key.
/// </summary>
public class AgentSkillArchiveException : Exception
{
    public AgentSkillArchiveException(string message) : base(message)
    {
    }
}