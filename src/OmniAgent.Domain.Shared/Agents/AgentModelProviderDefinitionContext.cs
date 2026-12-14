using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentModelProviderDefinitionContext : IAgentModelProviderDefinitionContext
{
    private readonly Dictionary<string, AgentModelProviderDefinition> _definitions = new(System.StringComparer.OrdinalIgnoreCase);

    public void Add(AgentModelProviderDefinition definition)
    {
        _definitions[definition.Id] = definition;
    }

    public Dictionary<string, AgentModelProviderDefinition> GetDefinitions() => _definitions;
}