using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentAuditLogAgentDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
}