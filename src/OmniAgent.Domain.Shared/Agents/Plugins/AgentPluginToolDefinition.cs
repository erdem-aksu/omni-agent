using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginToolDefinition
{
    public ILocalizableString DisplayName { get; init; } = null!;

    public ILocalizableString? Description { get; init; }
}