using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using OmniAgent.Agents;
using OmniAgent.Agents.Providers;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Localization;

namespace OmniAgent.Providers;

public class DbAgentModelProviderDefinitionResolver : IAgentModelProviderDefinitionResolver, ITransientDependency
{
    private readonly AgentModelProviderManager _agentModelProviderManager;
    private readonly IServiceProvider _serviceProvider;

    public DbAgentModelProviderDefinitionResolver(
        AgentModelProviderManager agentModelProviderManager,
        IServiceProvider serviceProvider)
    {
        _agentModelProviderManager = agentModelProviderManager;
        _serviceProvider = serviceProvider;
    }

    private IRepository<AgentModelProvider, Guid>? Repository =>
        _serviceProvider.GetService<IRepository<AgentModelProvider, Guid>>();

    public async Task<AgentModelProviderDefinition?> ResolveDefinitionAsync(string? providerId)
    {
        var slug = AgentModelProviderValidator.NormalizeSlug(providerId);

        if (_agentModelProviderManager.GetDefinition(slug) is { } compiledDefinition)
        {
            return compiledDefinition;
        }

        if (Repository == null)
        {
            return null;
        }

        var entity = (await Repository.GetListAsync(x => x.Slug == slug && x.IsEnabled)).FirstOrDefault();

        return entity == null ? null : MapToDefinition(entity);
    }

    public async Task<List<AgentModelProviderDefinition>> GetDbDefinitionsAsync()
    {
        if (Repository == null)
        {
            return [];
        }

        var entities = await Repository.GetListAsync(x => x.IsEnabled);

        return entities.Select(MapToDefinition).ToList();
    }

    public static AgentModelProviderDefinition MapToDefinition(AgentModelProvider entity)
    {
        var definition = new AgentModelProviderDefinition
        {
            Id = entity.Slug,
            EntityId = entity.Id,
            DisplayName = new LocalizableString(entity.DisplayName),
            Modalities = entity.Modalities,
            DefaultEndpoint = entity.DefaultEndpoint,
            ModelsEndpoint = entity.ModelsEndpoint,
            ProtocolKind = entity.ProtocolKind,
            IsEnabled = entity.IsEnabled,
            IsDbDefined = true,
            SupportsFunctionCalling = entity.SupportsFunctionCalling,
            SupportsStreaming = entity.SupportsStreaming,
            ContextLength = entity.ContextLength,
            Fields = ParseFields(entity)
        };

        return definition;
    }

    public static List<AgentModelProviderFieldDefinition> ParseFields(AgentModelProvider entity)
    {
        if (!entity.ExtraProperties.TryGetValue("Fields", out var rawValue) || rawValue == null)
        {
            return [];
        }

        try
        {
            var json = rawValue.ToString();
            return string.IsNullOrWhiteSpace(json)
                ? []
                : JsonConvert.DeserializeObject<List<AgentModelProviderFieldDefinition>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}