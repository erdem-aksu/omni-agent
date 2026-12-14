using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

public interface IAgentPluginDefinitionProvider : ITransientDependency
{
    void Define(IAgentPluginDefinitionContext context);
}