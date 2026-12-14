using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentSkillDto : AuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid UserId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string Instructions { get; set; } = null!;

    public string? ExtraFrontmatter { get; set; }

    /// <summary>
    /// Only filled when a single skill is read.
    /// </summary>
    public List<AgentSkillFileDto> Files { get; set; } = [];

    /// <summary>
    /// Only filled when the skills are listed.
    /// </summary>
    public int FileCount { get; set; }
}