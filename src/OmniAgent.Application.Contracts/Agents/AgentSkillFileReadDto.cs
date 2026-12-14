using System;

namespace OmniAgent.Agents;

public class AgentSkillFileReadDto
{
    public Guid SkillId { get; set; }

    public string Path { get; set; } = null!;
}