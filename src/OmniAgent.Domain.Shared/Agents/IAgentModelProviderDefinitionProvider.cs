using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public interface IAgentModelProviderDefinitionProvider : ITransientDependency
{
    void Define(IAgentModelProviderDefinitionContext context);
}