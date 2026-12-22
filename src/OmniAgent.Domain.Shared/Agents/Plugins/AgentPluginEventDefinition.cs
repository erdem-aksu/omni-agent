using System;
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

    /// <summary>
    /// Builds, for the target agent id, the run used when this event has no user automation listening.
    /// Declared by trusted code; per-agent configuration only decides whether the owning plugin is enabled.
    /// </summary>
    public Func<Guid, AutomationTemplate>? CreateBuiltInTemplate { get; set; }
}