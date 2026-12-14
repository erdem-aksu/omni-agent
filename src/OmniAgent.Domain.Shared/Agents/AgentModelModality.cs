using System;

namespace OmniAgent.Agents;

[Flags]
public enum AgentModelModality
{
    Language = 1,
    Image = 2,
    Video = 4,
    Audio = 8,
    Embedding = 16
}