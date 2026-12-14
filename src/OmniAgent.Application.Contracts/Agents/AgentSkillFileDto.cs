using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentSkillFileDto
{
    public string Path { get; set; } = null!;

    [DisableAuditing]
    public string Content { get; set; } = null!;
}