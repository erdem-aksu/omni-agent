using System;
using System.Threading.Tasks;
using OmniAgent.Localization;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginUiActionDefinition
{
    public PluginUiActionType Type { get; init; }

    public string? Name { get; init; }

    public ILocalizableString? DisplayName { get; init; }

    public Func<IAgentPlugin, Task<string?>>? UrlFactory { get; init; }

    public Func<IAgentPlugin, Task<string?>>? ActionFactory { get; init; }
}

[DisableLocalization]
public enum PluginUiActionType
{
    Redirect,

    OnSave,

    Action
}