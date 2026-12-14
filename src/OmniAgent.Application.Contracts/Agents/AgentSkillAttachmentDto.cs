using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentSkillAttachmentDto
{
    public Guid SkillId { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Instructions { get; set; }

    /// <summary>
    /// Changes whenever the skill or one of its files changes.
    /// </summary>
    public string? Version { get; set; }

    public List<AgentSkillFileInfoDto> Files { get; set; } = [];
}
