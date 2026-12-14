using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentAvailableModelRequestDto : EntityDto<Guid?>
{
    public string? Type { get; set; }

    public AgentModelConfigUpsertDto ModelConfig { get; set; } = new();
}