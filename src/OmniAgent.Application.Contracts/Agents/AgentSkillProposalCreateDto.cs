using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentSkillProposalCreateDto
{
    public string? SessionId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    [DisableAuditing]
    public string? Instructions { get; set; }

    public List<AgentSkillFileDto> Files { get; set; } = [];

    public List<string> DeletedFiles { get; set; } = [];

    public string? Reason { get; set; }
}