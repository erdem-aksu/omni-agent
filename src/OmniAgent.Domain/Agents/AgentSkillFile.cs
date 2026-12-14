using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentSkillFile : Entity<Guid>
{
    public Guid SkillId { get; set; }

    public string Path { get; set; } = null!;

    [DisableAuditing]
    public string Content { get; set; } = null!;

    public int Length { get; set; }

    public AgentSkillFile()
    {
    }

    public AgentSkillFile(Guid id) : base(id)
    {
    }
}