using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentSkillUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    [DisableAuditing]
    public string Instructions { get; set; } = null!;

    [DisableAuditing]
    public string? ExtraFrontmatter { get; set; }

    /// <summary>
    /// The complete set of files, or null to leave them unchanged.
    /// </summary>
    public List<AgentSkillFileDto>? Files { get; set; }
}
