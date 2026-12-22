using System;
using OmniAgent.Localization;

namespace OmniAgent.Agents;

[DisableLocalization]
[Flags]
public enum AgentModelModality
{
    Language = 1,
    Image = 2,
    Video = 4,
    Audio = 8,
    Embedding = 16
}