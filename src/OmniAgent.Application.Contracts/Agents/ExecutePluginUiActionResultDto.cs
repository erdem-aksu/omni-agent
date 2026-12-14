using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public class ExecutePluginUiActionResultDto
{
    public AgentPluginConfigurationDictionary Configuration { get; set; } = [];

    public string? Message { get; set; }
}