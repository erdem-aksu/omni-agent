using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public interface IAgentKernelPlugin : IAgentPlugin
{
    Task InitializeAsync(AgentKernelPluginContext context);

    KernelPlugin CreateKernelPlugin();
}