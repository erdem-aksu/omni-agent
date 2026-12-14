using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentAvailableFunctionsRequestDto : EntityDto<Guid?>
{
    public AgentModelConfigUpsertDto ModelConfig { get; set; } = new();


    public List<AgentMcpServerUpsertDto> McpServers { get; set; } = [];

    public List<AgentPluginUpsertDto> Plugins { get; set; } = [];
}