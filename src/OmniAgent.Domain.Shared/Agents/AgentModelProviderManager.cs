using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentModelProviderManager : ISingletonDependency
{
    private readonly Lazy<Dictionary<string, AgentModelProviderDefinition>> _definitions;
    private readonly IServiceProvider _serviceProvider;
    private readonly AgentModelProviderOptions _options;

    public AgentModelProviderManager(
        IOptions<AgentModelProviderOptions> options,
        IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _options = options.Value;

        _definitions = new Lazy<Dictionary<string, AgentModelProviderDefinition>>(LoadDefinitions, true);
    }

    private Dictionary<string, AgentModelProviderDefinition> LoadDefinitions()
    {
        var context = new AgentModelProviderDefinitionContext();

        using (var scope = _serviceProvider.CreateScope())
        {
            var providers = _options
                .DefinitionProviders
                .Select(p => scope.ServiceProvider.GetService(p) as IAgentModelProviderDefinitionProvider)
                .Where(p => p != null)
                .ToList();

            foreach (var provider in providers)
            {
                provider!.Define(context);
            }
        }

        return context.GetDefinitions();
    }

    public AgentModelProviderDefinition? GetDefinition(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return _definitions.Value.GetValueOrDefault(id.Trim());
    }

    public bool IsCompiledProvider(string? id) => GetDefinition(id) != null;

    public List<AgentModelProviderDefinition> GetAllDefinitions() =>
        [.. _definitions.Value.Values];

    public List<AgentModelProviderDefinition> GetDefinitions(AgentModelModality modality) =>
        _definitions.Value.Values.Where(x => x.Modalities.HasFlag(modality)).ToList();

    public IReadOnlySet<string> GetProviderIds(AgentModelModality modality) =>
        GetDefinitions(modality).Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
}