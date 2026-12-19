namespace OmniAgent.Agents.Plugins.Providers;

public class AgentMemoryPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "AgentMemory",
                DisplayName = LS("Plugin.AgentMemory"),
                Description = LS("Plugin.AgentMemoryDescription"),
                Icon = "psychology",
                DisplayOrder = 44,
                PluginType = typeof(IAgentMemoryPlugin)
            }
        );
    }
}