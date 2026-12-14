namespace OmniAgent.Agents.Plugins;

public interface IAgentPlugin
{
    AgentPluginConfigurationDictionary Configuration { get; }

    AgentPluginDefinition Definition { get; }
}