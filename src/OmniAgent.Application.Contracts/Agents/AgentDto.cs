using System;
using System.Collections.Generic;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Nodes;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentDto : AuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid NodeId { get; set; }

    public Guid UserId { get; set; }

    public AgentStatus Status { get; set; }

    public NodeKind NodeKind { get; set; }

    public string Name { get; set; } = null!;

    public string Version { get; set; } = null!;

    public string? Description { get; set; }

    public List<string> RequiredTags { get; set; } = [];

    public AgentResourceLimitsDto ResourceLimits { get; set; } = new();

    public AgentModelConfigDto ModelConfig { get; set; } = null!;

    public List<AgentMcpServerDto> McpServers { get; set; } = [];

    public List<AgentPluginDto> Plugins { get; set; } = [];

    /// <summary>
    /// Plugins the server disabled during the last save, for example because the agent moved to a
    /// node kind they do not support. Only set on the result of a save; never persisted.
    /// </summary>
    public List<string> DisabledPlugins { get; set; } = [];

    public List<AgentToolPolicyRule> ToolPolicies { get; set; } = [];

    public List<AutomationDto> Automations { get; set; } = [];

    public bool AllowSkillProposals { get; set; }

    public List<AgentSkillAttachmentDto> Skills { get; set; } = [];
}