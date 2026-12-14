using System;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentLogDto : ExtensibleCreationAuditedEntityDto<Guid>
{
    [DisableAuditing]
    public string Message { get; set; } = null!;
}