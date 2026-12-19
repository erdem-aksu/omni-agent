using System;
using System.Collections.Generic;
using OmniAgent.Agents.ToolPolicies;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid NodeId { get; set; }

    public Guid UserId { get; set; }

    public AgentStatus Status { get; set; }

    public string Name { get; set; } = null!;

    public string Version { get; set; } = null!;

    public string? Description { get; set; }

    public List<string> RequiredTags { get; set; } = [];

    public AgentResourceLimitsDto ResourceLimits { get; set; } = new();

    public AgentModelConfigUpsertDto ModelConfig { get; set; } = new();


    public List<AgentMcpServerUpsertDto> McpServers { get; set; } = [];

    public List<AgentPluginUpsertDto> Plugins { get; set; } = [];

    public List<AgentToolPolicyRule> ToolPolicies { get; set; } = [];

    public List<AutomationUpsertDto> Automations { get; set; } = [];

    public List<Guid>? SkillIds { get; set; }

    /// <summary>
    /// Null leaves the setting unchanged; only the agent owner can change it.
    /// </summary>
    public bool? AllowSkillProposals { get; set; }
}