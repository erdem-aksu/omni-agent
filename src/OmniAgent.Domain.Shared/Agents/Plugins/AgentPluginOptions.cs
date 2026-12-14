using Volo.Abp.Collections;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginOptions
{
    public ITypeList<IAgentPluginDefinitionProvider> DefinitionProviders { get; }

    public AgentPluginOptions()
    {
        DefinitionProviders = new TypeList<IAgentPluginDefinitionProvider>();
    }
}