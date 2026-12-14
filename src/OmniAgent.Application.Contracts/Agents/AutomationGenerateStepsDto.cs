using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AutomationGenerateStepsDto : EntityDto<Guid?>
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AgentModelConfigUpsertDto ModelConfig { get; set; } = new();


    public List<AgentMcpServerUpsertDto> McpServers { get; set; } = [];

    public List<AgentPluginUpsertDto> Plugins { get; set; } = [];

    public string AutomationDescription { get; set; } = null!;

    public AutomationType AutomationType { get; set; }

    public StepExecutionMode StepMode { get; set; }

    public string? TriggerEventName { get; set; }
}