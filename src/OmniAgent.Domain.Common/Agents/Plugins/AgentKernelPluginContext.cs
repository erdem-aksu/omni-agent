using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentKernelPluginContext
{
    public Kernel Kernel { get; init; } = null!;

    public AgentPluginDefinition Definition { get; init; } = null!;

    public AgentPluginConfigurationDictionary Configuration { get; init; } = null!;
}