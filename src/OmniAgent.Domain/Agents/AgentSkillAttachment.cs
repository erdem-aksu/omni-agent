using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentSkillAttachment : CreationAuditedEntity<Guid>
{
    public Guid AgentId { get; set; }

    public Guid SkillId { get; set; }

    public Agent Agent { get; set; } = null!;

    public AgentSkill Skill { get; set; } = null!;

    public AgentSkillAttachment()
    {
    }

    public AgentSkillAttachment(Guid id) : base(id)
    {
    }
}
