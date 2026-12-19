using System;
using System.Collections.Generic;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Nodes;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Identity;

namespace OmniAgent.Agents;

public class Agent : FullAuditedAggregateRoot<Guid>
{
    public Guid UserId { get; set; }

    public Guid NodeId { get; set; }

    public AgentStatus Status { get; set; }

    public string Name { get; set; } = null!;

    public string Version { get; set; } = null!;

    public string? Description { get; set; }

    public string? ContainerId { get; set; }

    [DisableAuditing]
    public string? ClientTokenHash { get; set; }

    [DisableAuditing]
    public int FailedAttempts { get; set; }

    public List<string> RequiredTags { get; set; } = [];

    public ICollection<AgentLog> Logs { get; set; } = new List<AgentLog>();

    public ICollection<AgentKnowledge> Knowledges { get; set; } = new List<AgentKnowledge>();

    public ICollection<AgentMcpServer> McpServers { get; set; } = new List<AgentMcpServer>();

    public ICollection<AgentPlugin> Plugins { get; set; } = new List<AgentPlugin>();

    public ICollection<Automation> Automations { get; set; } = new List<Automation>();

    public List<AgentToolPolicyRule> ToolPolicies { get; set; } = [];

    public bool AllowSkillProposals { get; set; }

    public ICollection<AgentSkillAttachment> SkillAttachments { get; set; } = new List<AgentSkillAttachment>();

    public IdentityUser User { get; set; } = null!;

    public Node Node { get; set; } = null!;

    public LibraryAutomation? LibraryAutomation { get; set; }

    public AgentModelConfig ModelConfig
    {
        get => field ?? new AgentModelConfig();
        init;
    } = new();

    public AgentResourceLimits ResourceLimits
    {
        get => field ?? new AgentResourceLimits();
        init;
    } = new();

    public Agent()
    {
    }

    public Agent(Guid id) : base(id)
    {
    }
}