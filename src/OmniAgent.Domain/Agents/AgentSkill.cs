using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Identity;

namespace OmniAgent.Agents;

public class AgentSkill : AuditedAggregateRoot<Guid>
{
    public Guid UserId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    [DisableAuditing]
    public string Instructions { get; set; } = null!;

    /// <summary>
    /// SKILL.md frontmatter other than name and description, kept as written.
    /// </summary>
    [DisableAuditing]
    public string? ExtraFrontmatter { get; set; }

    public IdentityUser User { get; set; } = null!;

    public ICollection<AgentSkillFile> Files { get; set; } = new List<AgentSkillFile>();

    public AgentSkill()
    {
    }

    public AgentSkill(Guid id) : base(id)
    {
    }
}