using System.Collections.Generic;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginEventDefinition
{
    public string Name { get; set; } = null!;

    public ILocalizableString DisplayName { get; set; } = null!;

    public ILocalizableString? Description { get; set; }

    public bool IsExternalChannel { get; set; }

    public bool IsAutomationTrigger { get; set; } = true;

    public List<string> EventDataFields { get; set; } = [];
}