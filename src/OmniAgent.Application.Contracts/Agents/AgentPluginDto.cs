using System;
using OmniAgent.Agents.Plugins;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentPluginDto : AuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string PluginName { get; set; } = null!;

    public bool IsEnabled { get; set; }

    [DisableAuditing]
    public AgentPluginConfigurationDictionary Configuration { get; set; } = new();
}