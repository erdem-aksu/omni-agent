using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentSkillProposalDto : EntityDto<Guid>
{
    public string? AgentName { get; set; }

    public Guid? SkillId { get; set; }

    /// <summary>
    /// The stamp of the live skill the proposal is shown against; approval requires it.
    /// </summary>
    public string? SkillConcurrencyStamp { get; set; }

    public string? Reason { get; set; }

    public DateTime CreationTime { get; set; }

    public AgentSkillPackageDto? Current { get; set; }

    public AgentSkillPackageDto Proposed { get; set; } = null!;
}