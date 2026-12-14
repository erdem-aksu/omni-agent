using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.SemanticKernel.ModelProvider;

public class CompositeModelProvider : ICompositeModelProvider, ITransientDependency
{
    private readonly IServiceProvider _serviceProvider;
    private readonly AgentModelProviderManager _agentModelProviderManager;
    private readonly Lazy<Dictionary<string, IModelProvider>> _modelProviders;

    public CompositeModelProvider(
        IServiceProvider serviceProvider,
        AgentModelProviderManager agentModelProviderManager)
    {
        _serviceProvider = serviceProvider;
        _agentModelProviderManager = agentModelProviderManager;

        _modelProviders = new Lazy<Dictionary<string, IModelProvider>>(BuildModelProviderMap, true);
    }

    public async Task<IDictionary<AgentModelType, List<ModelInfo>>> GetAvailableModelsAsync(
        string? providerType,
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        var providerId = Normalize(providerType);
        IModelProvider? service = _modelProviders.Value.GetValueOrDefault(providerId);
        var effectiveEndpoint = endpoint;

        if (service == null)
        {
            var definition = await ResolveDbDefinitionAsync(providerId);

            if (definition?.ProtocolKind != null)
            {
                var driverId = Normalize(definition.ProtocolKind) switch
                {
                    AgentModelProtocolIds.OpenAICompatible => AgentModelProtocolIds.OpenAICompatibleProviderId,
                    AgentModelProtocolIds.Anthropic => AgentModelProtocolIds.AnthropicProviderId,
                    AgentModelProtocolIds.Ollama => AgentModelProtocolIds.OllamaProviderId,
                    _ => null
                };

                if (driverId != null)
                {
                    service = _modelProviders.Value.GetValueOrDefault(driverId);
                    effectiveEndpoint = definition.ModelsEndpoint ?? endpoint ?? definition.DefaultEndpoint;
                }
            }
        }

        if (service == null)
        {
            return new Dictionary<AgentModelType, List<ModelInfo>>();
        }

        List<ModelInfo> models = [];

        try
        {
            models = await service.GetAvailableModelsAsync(apiKey, effectiveEndpoint, cancellationToken);
        }
        catch
        {
            // ignored
        }

        return models.GroupBy(m => m.Type).ToDictionary(g => g.Key, g => g.ToList());
    }

    private Dictionary<string, IModelProvider> BuildModelProviderMap()
    {
        var map = new Dictionary<string, IModelProvider>(StringComparer.OrdinalIgnoreCase);

        foreach (var type in typeof(IModelProvider).Assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface || !type.IsAssignableTo(typeof(IModelProvider)))
            {
                continue;
            }

            try
            {
                if (_serviceProvider.GetService(type) is IModelProvider provider)
                {
                    map[Normalize(provider.ProviderId)] = provider;
                }
            }
            catch
            {
                // ignore
            }
        }

        return map;
    }

    private async Task<AgentModelProviderDefinition?> ResolveDbDefinitionAsync(string providerId)
    {
        if (_agentModelProviderManager.GetDefinition(providerId) is { } compiledDefinition)
        {
            return compiledDefinition;
        }

        try
        {
            var resolver = _serviceProvider.GetService<IAgentModelProviderDefinitionResolver>();

            return resolver == null ? null : await resolver.ResolveDefinitionAsync(providerId);
        }
        catch
        {
            // ignore
            return null;
        }
    }

    private static string Normalize(string? providerId) =>
        providerId?.Trim().ToLowerInvariant() ?? string.Empty;
}