using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public static class AgentPluginManagerExtensions
{
    public static async Task<IAgentKernelPlugin?> CreatePluginInstanceAsync(
        this AgentPluginManager agentPluginManager,
        string name,
        Kernel kernel,
        IServiceProvider serviceProvider,
        AgentPluginConfigurationDictionary? configuration = null
    )
    {
        var definition = agentPluginManager.GetPluginDefinition(name);
        if (definition == null)
        {
            return null;
        }

        var plugin = (IAgentKernelPlugin) serviceProvider.GetRequiredService(definition.PluginType);

        configuration ??= new AgentPluginConfigurationDictionary().SetDefaultValues(definition.FieldDefinitions);

        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Kernel = kernel,
                Definition = definition,
                Configuration = configuration
            }
        );

        return plugin;
    }
}