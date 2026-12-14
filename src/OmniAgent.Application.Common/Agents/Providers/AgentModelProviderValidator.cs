using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OmniAgent.Helpers;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Providers;

public class AgentModelProviderValidator : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private IStringLocalizer<OmniAgentResource> L =>
        LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>();

    private readonly AgentModelProviderManager _agentModelProviderManager;
    private readonly IServiceProvider _serviceProvider;

    public AgentModelProviderValidator(
        AgentModelProviderManager agentModelProviderManager,
        IServiceProvider serviceProvider)
    {
        _agentModelProviderManager = agentModelProviderManager;
        _serviceProvider = serviceProvider;
    }

    public IReadOnlySet<string> LanguageProviderTypes => GetProviderIds(AgentModelModality.Language);

    public IReadOnlySet<string> ImageProviderTypes => GetProviderIds(AgentModelModality.Image);

    public IReadOnlySet<string> VideoProviderTypes => GetProviderIds(AgentModelModality.Video);

    public IReadOnlySet<string> AudioProviderTypes => GetProviderIds(AgentModelModality.Audio);

    public IReadOnlySet<string> EmbeddingProviderTypes => GetProviderIds(AgentModelModality.Embedding);

    public async Task ValidateAsync(
        string? type,
        string? imageType,
        string? videoType,
        string? audioType,
        string? embeddingType)
    {
        var definitions = await GetMergedDefinitionsAsync();

        ValidateProvider(type, definitions, AgentModelModality.Language, L["TextModel"]);

        if (!string.IsNullOrWhiteSpace(imageType))
        {
            ValidateProvider(imageType, definitions, AgentModelModality.Image, L["ImageModel"]);
        }

        if (!string.IsNullOrWhiteSpace(videoType))
        {
            ValidateProvider(videoType, definitions, AgentModelModality.Video, L["VideoModel"]);
        }

        if (!string.IsNullOrWhiteSpace(audioType))
        {
            ValidateProvider(audioType, definitions, AgentModelModality.Audio, L["AudioModel"]);
        }

        if (!string.IsNullOrWhiteSpace(embeddingType))
        {
            ValidateProvider(embeddingType, definitions, AgentModelModality.Embedding, L["EmbeddingModel"]);
        }
    }

    public async Task ValidateExtraFieldsAsync(AgentModelConfigUpsertDto config)
    {
        var definitions = await GetMergedDefinitionsAsync();

        ValidateExtraFields(config.Type, AgentModelModality.Language, definitions, config.ExtraProperties);
        ValidateExtraFields(config.ImageType, AgentModelModality.Image, definitions, config.ExtraProperties);
        ValidateExtraFields(config.VideoType, AgentModelModality.Video, definitions, config.ExtraProperties);
        ValidateExtraFields(config.AudioType, AgentModelModality.Audio, definitions, config.ExtraProperties);
        ValidateExtraFields(config.EmbeddingType, AgentModelModality.Embedding, definitions, config.ExtraProperties);
    }

    public async Task ValidateExtraFieldsAsync(LibraryAutomationModelConfigDto config)
    {
        var definitions = await GetMergedDefinitionsAsync();

        ValidateExtraFields(config.Type, AgentModelModality.Language, definitions, config.ExtraProperties);
        ValidateExtraFields(config.ImageType, AgentModelModality.Image, definitions, config.ExtraProperties);
        ValidateExtraFields(config.VideoType, AgentModelModality.Video, definitions, config.ExtraProperties);
        ValidateExtraFields(config.AudioType, AgentModelModality.Audio, definitions, config.ExtraProperties);
        ValidateExtraFields(config.EmbeddingType, AgentModelModality.Embedding, definitions, config.ExtraProperties);
    }

    private void ValidateExtraFields(
        string? slug,
        AgentModelModality modality,
        List<AgentModelProviderDefinition> definitions,
        IReadOnlyDictionary<string, object?> extraProperties)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return;
        }

        var definition = definitions.FirstOrDefault(x => string.Equals(x.Id, NormalizeSlug(slug), StringComparison.OrdinalIgnoreCase));
        if (definition == null)
        {
            return;
        }

        foreach (var field in definition.Fields.Where(f => f.Modality == modality))
        {
            if (!extraProperties.TryGetValue(field.Name, out var rawValue) || rawValue == null)
            {
                continue;
            }

            var label = string.IsNullOrWhiteSpace(field.Label) ? field.Name : L[field.Label!].Value;
            object? converted;
            try
            {
                converted = TypeConversionHelper.ChangeType(
                    rawValue,
                    field.Type switch
                    {
                        "int" => typeof(int),
                        "double" => typeof(double),
                        "bool" => typeof(bool),
                        _ => typeof(string)
                    }
                );
            }
            catch
            {
                throw new UserFriendlyException(L["Validation:InvalidValue", label]);
            }

            if (converted is string text)
            {
                if ((field.MaxLength.HasValue && text.Length > field.MaxLength.Value) ||
                    (field.Options is { Count: > 0 } && !field.Options.Contains(text, StringComparer.OrdinalIgnoreCase)))
                {
                    throw new UserFriendlyException(L["Validation:InvalidValue", label]);
                }
            }
            else if (converted is not null && (field.Min.HasValue || field.Max.HasValue))
            {
                var number = Convert.ToDouble(converted, CultureInfo.InvariantCulture);
                if ((field.Min.HasValue && number < field.Min.Value) || (field.Max.HasValue && number > field.Max.Value))
                {
                    throw new UserFriendlyException(L["Validation:InvalidValue", label]);
                }
            }
        }
    }

    public async Task EnrichSnapshotAsync(AgentModelConfigDto config)
    {
        var definition = await ResolveDefinitionAsync(config.Type);

        if (definition == null)
        {
            return;
        }

        config.ProviderProtocolKind = definition.ProtocolKind;
        config.ProviderDefaultEndpoint = definition.DefaultEndpoint;
        config.ProviderSupportsFunctionCalling = definition.SupportsFunctionCalling;
        config.ProviderSupportsStreaming = definition.SupportsStreaming;
        config.ProviderContextLength = definition.ContextLength > 0 ? definition.ContextLength : null;
    }

    public async Task<AgentModelProviderDefinition?> ResolveDefinitionAsync(string? providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        var slug = NormalizeSlug(providerId);

        if (_agentModelProviderManager.GetDefinition(slug) is { } compiledDefinition)
        {
            return compiledDefinition;
        }

        var resolver = GetResolver();

        return resolver == null ? null : await resolver.ResolveDefinitionAsync(slug);
    }

    public async Task<List<AgentModelProviderDefinition>> GetMergedDefinitionsAsync()
    {
        var definitions = _agentModelProviderManager.GetAllDefinitions().ToList();
        var resolver = GetResolver();

        if (resolver != null)
        {
            foreach (var dbDefinition in await resolver.GetDbDefinitionsAsync())
            {
                if (definitions.Any(x => string.Equals(x.Id, dbDefinition.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                definitions.Add(dbDefinition);
            }
        }

        return definitions;
    }

    public static string NormalizeSlug(string? providerId) =>
        providerId?.Trim().ToLowerInvariant() ?? string.Empty;

    private IAgentModelProviderDefinitionResolver? GetResolver() =>
        _serviceProvider.GetService<IAgentModelProviderDefinitionResolver>();

    private IReadOnlySet<string> GetProviderIds(AgentModelModality modality) =>
        _agentModelProviderManager.GetProviderIds(modality);

    private void ValidateProvider(
        string? providerId,
        List<AgentModelProviderDefinition> definitions,
        AgentModelModality modality,
        string modalityName)
    {
        var slug = NormalizeSlug(providerId);
        var definition = definitions.FirstOrDefault(x => string.Equals(x.Id, slug, StringComparison.OrdinalIgnoreCase));

        if (definition == null || !definition.Modalities.HasFlag(modality) || !definition.IsEnabled)
        {
            throw new UserFriendlyException(L["UnsupportedModelProviderForModality", modalityName, providerId ?? string.Empty]);
        }
    }
}