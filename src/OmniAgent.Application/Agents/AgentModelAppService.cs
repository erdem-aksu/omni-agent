using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Providers;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using OmniAgent.SemanticKernel.ModelProvider;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Reflection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentModelAppService : OmniAgentAppService, IAgentModelAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly AgentKernelBuilder _agentKernelBuilder;

    public AgentModelAppService(
        IRepository<Agent, Guid> agentRepository,
        IStringEncryptionService stringEncryptionService,
        AgentKernelBuilder agentKernelBuilder)
    {
        _agentRepository = agentRepository;
        _stringEncryptionService = stringEncryptionService;
        _agentKernelBuilder = agentKernelBuilder;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentFunctionDto>> AvailableFunctionsAsync(AgentAvailableFunctionsRequestDto input)
    {
        var dto = ObjectMapper.Map<AgentAvailableFunctionsRequestDto, AgentDto>(input);

        if (input.Id.HasValue)
        {
            var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
            var userId = CurrentUser.GetId();
            var entity = await _agentRepository.GetAsync(
                x => x.Id == input.Id && (hasPermission || x.UserId == userId),
                q => q.Include(x => x.ModelConfig)
            );

            if (dto.ModelConfig.Type == entity.ModelConfig.Type)
            {
                dto.ModelConfig.ApiKey = string.IsNullOrEmpty(dto.ModelConfig.ApiKey) ? _stringEncryptionService.Decrypt(entity.ModelConfig.ApiKey) : dto.ModelConfig.ApiKey;
                dto.ModelConfig.ApiSecret = string.IsNullOrEmpty(dto.ModelConfig.ApiSecret) ? _stringEncryptionService.Decrypt(entity.ModelConfig.ApiSecret) : dto.ModelConfig.ApiSecret;
            }

            if (dto.ModelConfig.ImageType == entity.ModelConfig.ImageType)
            {
                dto.ModelConfig.ImageApiKey = string.IsNullOrEmpty(dto.ModelConfig.ImageApiKey) ? _stringEncryptionService.Decrypt(entity.ModelConfig.ImageApiKey) : dto.ModelConfig.ImageApiKey;
                dto.ModelConfig.ImageApiSecret = string.IsNullOrEmpty(dto.ModelConfig.ImageApiSecret) ? _stringEncryptionService.Decrypt(entity.ModelConfig.ImageApiSecret) : dto.ModelConfig.ImageApiSecret;
            }

            if (dto.ModelConfig.VideoType == entity.ModelConfig.VideoType)
            {
                dto.ModelConfig.VideoApiKey = string.IsNullOrEmpty(dto.ModelConfig.VideoApiKey) ? _stringEncryptionService.Decrypt(entity.ModelConfig.VideoApiKey) : dto.ModelConfig.VideoApiKey;
                dto.ModelConfig.VideoApiSecret = string.IsNullOrEmpty(dto.ModelConfig.VideoApiSecret) ? _stringEncryptionService.Decrypt(entity.ModelConfig.VideoApiSecret) : dto.ModelConfig.VideoApiSecret;
            }

            if (dto.ModelConfig.AudioType == entity.ModelConfig.AudioType)
            {
                dto.ModelConfig.AudioApiKey = string.IsNullOrEmpty(dto.ModelConfig.AudioApiKey) ? _stringEncryptionService.Decrypt(entity.ModelConfig.AudioApiKey) : dto.ModelConfig.AudioApiKey;
                dto.ModelConfig.AudioApiSecret = string.IsNullOrEmpty(dto.ModelConfig.AudioApiSecret) ? _stringEncryptionService.Decrypt(entity.ModelConfig.AudioApiSecret) : dto.ModelConfig.AudioApiSecret;
            }

            if (dto.ModelConfig.EmbeddingType == entity.ModelConfig.EmbeddingType)
            {
                dto.ModelConfig.EmbeddingApiKey = string.IsNullOrEmpty(dto.ModelConfig.EmbeddingApiKey) ? _stringEncryptionService.Decrypt(entity.ModelConfig.EmbeddingApiKey) : dto.ModelConfig.EmbeddingApiKey;
                dto.ModelConfig.EmbeddingApiSecret = string.IsNullOrEmpty(dto.ModelConfig.EmbeddingApiSecret) ? _stringEncryptionService.Decrypt(entity.ModelConfig.EmbeddingApiSecret) : dto.ModelConfig.EmbeddingApiSecret;
            }
        }

        var kernel = await _agentKernelBuilder.BuildKernelAsync(dto, initModels: false);
        var pluginData = kernel.Data.TryGetValue("Plugins", out var pluginsObj) && pluginsObj is List<IAgentKernelPlugin> pluginList
            ? pluginList
            : [];

        var availableFunctions = kernel.Plugins
            .GroupJoin(
                pluginData,
                kernelPlugin => kernelPlugin.Name,
                pluginInstance => pluginInstance.Definition.Name,
                (kernelPlugin, pluginInstance) => (KernelPlugin: kernelPlugin, PluginDefinition: pluginInstance.FirstOrDefault()?.Definition)
            )
            .SelectMany(
                o => o.KernelPlugin.Select(
                    f =>
                    {
                        var pluginDisplayName = o.PluginDefinition?.DisplayName.Localize(StringLocalizerFactory) ?? f.PluginName;
                        var displayName = f.Name;
                        var description = f.Description;

                        if (o.PluginDefinition != null)
                        {
                            if (L[$"Plugin.{o.PluginDefinition.Name}.{f.Name}"] is { ResourceNotFound: false } localizedDisplayName)
                            {
                                displayName = localizedDisplayName.Value;
                            }

                            if (L[$"Plugin.{o.PluginDefinition.Name}.{f.Name}Description"] is { ResourceNotFound: false } localizedDescription)
                            {
                                description = localizedDescription.Value;
                            }
                        }

                        return new AgentFunctionDto
                        {
                            Name = f.Name,
                            DisplayName = displayName,
                            PluginName = f.PluginName,
                            PluginDisplayName = pluginDisplayName,
                            FullyQualifiedName = !string.IsNullOrEmpty(f.PluginName) ? $"{f.PluginName}-{f.Name}" : f.Name,
                            FullyQualifiedDisplayName = !string.IsNullOrEmpty(pluginDisplayName) ? $"{pluginDisplayName} - {displayName}" : displayName,
                            Description = description,
                            Parameters = [
                                .. f.Metadata.Parameters.Select(
                                    p =>
                                    {
                                        var parameterType = p.ParameterType != null ? TypeHelper.StripNullable(p.ParameterType) : null;
                                        return new AgentFunctionParameterDto
                                        {
                                            Name = p.Name,
                                            Description = p.Description,
                                            Type = parameterType != null ? TypeHelper.GetFullNameHandlingNullableAndGenerics(parameterType) : null,
                                            SimplifiedType = parameterType != null ? TypeHelper.GetSimplifiedName(parameterType) : null,
                                            EnumValues = parameterType?.IsEnum == true ? [.. Enum.GetValues(parameterType).Cast<Enum>().Select(e => new NameValueDto(e.GetLocalizedName(L), e.GetStringValue()))] : null,
                                            IsEnumerableType = parameterType != null && TypeHelper.IsEnumerable(parameterType, out var innerType, false) && innerType != null && TypeHelper.IsPrimitiveExtended(innerType, includeEnums: true),
                                            IsRequired = p.IsRequired
                                        };
                                    }
                                )
                            ],
                            ReturnParameter = new AgentFunctionReturnParameterDto
                            {
                                Description = f.Metadata.ReturnParameter.Description
                            }
                        };
                    }
                )
            )
            .ToList();

        await AgentKernelBuilder.DisposeMcpClientsAsync(kernel);

        return availableFunctions;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<Dictionary<string, Dictionary<AgentModelType, List<NameValueDto>>>> AvailableModelsAsync(AgentAvailableModelRequestDto input)
    {
        var modelProvider = LazyServiceProvider.LazyGetRequiredService<ICompositeModelProvider>();

        Agent? entity = null;
        if (input.Id.HasValue)
        {
            var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
            var userId = CurrentUser.GetId();
            entity = await _agentRepository.GetAsync(
                x => x.Id == input.Id && (hasPermission || x.UserId == userId),
                q => q.Include(x => x.ModelConfig)
            );
        }

        var availableModels = new Dictionary<string, Dictionary<AgentModelType, List<NameValueDto>>>(StringComparer.OrdinalIgnoreCase);

        (string?, string?, string?, string?, string?, string?)[] configuredTypes =
        [
            (input.ModelConfig.Type, input.ModelConfig.ApiKey, input.ModelConfig.Endpoint, entity?.ModelConfig.Type, entity?.ModelConfig.ApiKey, entity?.ModelConfig.Endpoint),
            (input.ModelConfig.ImageType, input.ModelConfig.ImageApiKey, input.ModelConfig.ImageEndpoint, entity?.ModelConfig.ImageType, entity?.ModelConfig.ImageApiKey, entity?.ModelConfig.ImageEndpoint),
            (input.ModelConfig.VideoType, input.ModelConfig.VideoApiKey, input.ModelConfig.VideoEndpoint, entity?.ModelConfig.VideoType, entity?.ModelConfig.VideoApiKey, entity?.ModelConfig.VideoEndpoint),
            (input.ModelConfig.AudioType, input.ModelConfig.AudioApiKey, input.ModelConfig.AudioEndpoint, entity?.ModelConfig.AudioType, entity?.ModelConfig.AudioApiKey, entity?.ModelConfig.AudioEndpoint),
            (input.ModelConfig.EmbeddingType, input.ModelConfig.EmbeddingApiKey, input.ModelConfig.EmbeddingEndpoint, entity?.ModelConfig.EmbeddingType, entity?.ModelConfig.EmbeddingApiKey, entity?.ModelConfig.EmbeddingEndpoint)
        ];

        foreach (var (inputType, inputApiKey, inputEndpoint, entityType, entityApiKey, entityEndpoint) in configuredTypes)
        {
            if (string.IsNullOrWhiteSpace(inputType)
                || (!string.IsNullOrWhiteSpace(input.Type) && !string.Equals(input.Type, inputType, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var isSameProvider = string.Equals(inputType, entityType, StringComparison.OrdinalIgnoreCase);
            var apiKey = isSameProvider ? inputApiKey ?? _stringEncryptionService.Decrypt(entityApiKey) : inputApiKey;
            var endpoint = isSameProvider ? inputEndpoint ?? entityEndpoint : inputEndpoint;

            if (availableModels.ContainsKey(inputType))
            {
                continue;
            }

            var models = await modelProvider.GetAvailableModelsAsync(inputType, apiKey, endpoint);

            availableModels[inputType] = models.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Select(model => new NameValueDto(model.Name, model.Id)).ToList()
            );
        }

        return availableModels;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AgentModelProviderDefinitionDto>> GetProviderDefinitionsAsync()
    {
        var validator = LazyServiceProvider.LazyGetRequiredService<AgentModelProviderValidator>();
        var definitions = await validator.GetMergedDefinitionsAsync();
        var localizer = StringLocalizerFactory.Create<OmniAgentResource>();

        return definitions
            .Select(
                definition => new AgentModelProviderDefinitionDto
                {
                    Id = definition.Id,
                    EntityId = definition.EntityId,
                    DisplayName = definition.DisplayName.Localize(StringLocalizerFactory).Value,
                    Description = definition.Description?.Localize(StringLocalizerFactory).Value,
                    Modalities = definition.Modalities,
                    ProtocolKind = definition.ProtocolKind,
                    DefaultEndpoint = definition.DefaultEndpoint,
                    ModelsEndpoint = definition.ModelsEndpoint,
                    IsEnabled = definition.IsEnabled,
                    IsDbDefined = definition.IsDbDefined,
                    SupportsFunctionCalling = definition.SupportsFunctionCalling,
                    SupportsStreaming = definition.SupportsStreaming,
                    ContextLength = definition.ContextLength,
                    Fields = definition.Fields.Select(
                        field => new AgentModelProviderFieldDto
                        {
                            Name = field.Name,
                            Modality = field.Modality,
                            Type = field.Type,
                            Label = string.IsNullOrWhiteSpace(field.Label) ? field.Name : localizer[field.Label!].Value,
                            LabelKey = field.Label,
                            Options = field.Options,
                            Min = field.Min,
                            Max = field.Max,
                            MaxLength = field.MaxLength
                        }
                    ).ToList()
                }
            )
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}