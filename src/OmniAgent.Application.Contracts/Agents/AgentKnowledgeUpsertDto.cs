using System;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentKnowledgeUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid AgentId { get; set; }

    public string Title { get; set; } = null!;

    [DisableAuditing]
    public string? Content { get; set; }

    public string? FileName { get; set; }

    public byte[]? File { get; set; }
}