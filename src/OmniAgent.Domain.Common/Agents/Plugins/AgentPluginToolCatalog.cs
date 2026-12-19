using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginToolCatalog : ISingletonDependency
{
    private readonly ConcurrentDictionary<string, Task<List<AgentPluginToolInfo>>> _tools = new();
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IServiceScopeFactory _serviceScopeFactory;

    public AgentPluginToolCatalog(AgentPluginManager agentPluginManager, IServiceScopeFactory serviceScopeFactory)
    {
        _agentPluginManager = agentPluginManager;
        _serviceScopeFactory = serviceScopeFactory;
    }

    public Task<List<AgentPluginToolInfo>> GetToolsAsync(
        string pluginName,
        AgentPluginConfigurationDictionary? configuration = null) =>
        configuration == null
            ? _tools.GetOrAdd(pluginName, name => LoadToolsAsync(name, null))
            : LoadToolsAsync(pluginName, configuration);

    private async Task<List<AgentPluginToolInfo>> LoadToolsAsync(
        string pluginName,
        AgentPluginConfigurationDictionary? configuration)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();

            var plugin = await _agentPluginManager.CreatePluginInstanceAsync(
                pluginName,
                new Kernel(),
                scope.ServiceProvider,
                configuration
            );

            return plugin?.CreateKernelPlugin()
                       .Select(x => new AgentPluginToolInfo(x.Name, x.Description, x.RequiresApprovalByDefault()))
                       .ToList()
                   ?? [];
        }
        catch (Exception ex) when (ex is InvalidOperationException or NullReferenceException)
        {
            // ignore
            return [];
        }
    }
}

public record AgentPluginToolInfo(string Name, string Description, bool RequiresApprovalByDefault);

public static class KernelFunctionApprovalExtensions
{
    public static bool RequiresApprovalByDefault(this KernelFunction function) =>
        function.Metadata.AdditionalProperties.TryGetValue(AgentPluginToolApproval.DefaultMetadataKey, out var value)
        && value is true;

    public static IReadOnlyCollection<string> GetCommandLineArguments(this KernelFunction function) =>
        function.Metadata.AdditionalProperties.TryGetValue(AgentPluginToolApproval.CommandLineArgumentsMetadataKey, out var value)
        && value is IReadOnlyCollection<string> names
            ? names
            : [];
}