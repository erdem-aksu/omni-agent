using System;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentAuditLogDto : EntityDto<Guid>
{
    public DateTime CreationTime { get; set; }

    public Guid AgentId { get; set; }

    public string AgentName { get; set; } = null!;

    [DisableAuditing]
    public string Message { get; set; } = null!;
}