using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginDefinitionContext : IAgentPluginDefinitionContext
{
    private readonly Dictionary<string, AgentPluginDefinition> _definitions = new();

    public void Add(AgentPluginDefinition definition)
    {
        _definitions[definition.Name] = definition;
    }

    public Dictionary<string, AgentPluginDefinition> GetDefinitions()
    {
        return new Dictionary<string, AgentPluginDefinition>(_definitions);
    }
}