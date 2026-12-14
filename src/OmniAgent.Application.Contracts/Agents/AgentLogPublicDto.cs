using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentLogPublicDto : AuditedEntityDto<Guid>
{
    [DisableAuditing]
    public string Message { get; set; } = null!;

    [DisableAuditing]
    public Dictionary<string, string?> Data { get; set; } = new();
}