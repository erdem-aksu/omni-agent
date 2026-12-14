using System;
using OmniAgent.Agents.Plugins;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentPlugin : FullAuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string PluginName { get; set; } = null!;

    public bool IsEnabled { get; set; }

    [DisableAuditing]
    public AgentPluginConfigurationDictionary Configuration
    {
        get => field ?? new AgentPluginConfigurationDictionary();
        set;
    }

    public Agent Agent { get; set; } = null!;

    public AgentPlugin()
    {
    }

    public AgentPlugin(Guid id) : base(id)
    {
    }
}