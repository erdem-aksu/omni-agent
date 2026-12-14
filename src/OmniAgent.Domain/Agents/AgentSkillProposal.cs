using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Identity;

namespace OmniAgent.Agents;

/// <summary>
/// A change an agent asked for. It has no effect until the owner approves it.
/// </summary>
public class AgentSkillProposal : CreationAuditedEntity<Guid>
{
    public Guid UserId { get; set; }

    public Guid AgentId { get; set; }

    /// <summary>
    /// Null when the proposal is for a new skill.
    /// </summary>
    public Guid? SkillId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    [DisableAuditing]
    public string? Instructions { get; set; }

    /// <summary>
    /// JSON list of changed files; a null content removes the file.
    /// </summary>
    [DisableAuditing]
    public string? Files { get; set; }

    public string? Reason { get; set; }

    public IdentityUser User { get; set; } = null!;

    public Agent Agent { get; set; } = null!;

    public AgentSkill? Skill { get; set; }

    public AgentSkillProposal()
    {
    }

    public AgentSkillProposal(Guid id) : base(id)
    {
    }
}