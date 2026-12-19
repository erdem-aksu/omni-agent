using System;

namespace OmniAgent.Agents;

public class AgentMemoryDto
{
    public string Key { get; set; } = null!;

    public string Value { get; set; } = null!;

    public DateTime? UpdatedAtUtc { get; set; }
}