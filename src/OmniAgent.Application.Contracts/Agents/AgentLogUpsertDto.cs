using System;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentLogUpsertDto() : ExtensibleEntityDto(false)
{
    public Guid AgentId { get; set; }

    [DisableAuditing]
    public string Message { get; set; } = null!;
}