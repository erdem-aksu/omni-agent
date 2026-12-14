using System;
using OmniAgent.Agents.Plugins;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class ExecutePluginUiActionDto
{
    public string PluginName { get; set; } = null!;

    public string ActionName { get; set; } = null!;

    public Guid? PluginId { get; set; }

    [DisableAuditing]
    public AgentPluginConfigurationDictionary Configuration { get; set; } = new();
}
