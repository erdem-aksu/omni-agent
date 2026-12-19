using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using Newtonsoft.Json;
using OmniAgent.Agents.Providers;
using OmniAgent.Data;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using OmniAgent.Providers;
using Volo.Abp.Data;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class AgentModelProviderAppService : OmniAgentAppService, IAgentModelProviderAppService
{
    private readonly IRepository<AgentModelProvider, Guid> _agentModelProviderRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentModelProviderManager _agentModelProviderManager;

    public AgentModelProviderAppService(
        IRepository<AgentModelProvider, Guid> agentModelProviderRepository,
        IRepository<Agent, Guid> agentRepository,
        AgentModelProviderManager agentModelProviderManager)
    {
        _agentModelProviderRepository = agentModelProviderRepository;
        _agentRepository = agentRepository;
        _agentModelProviderManager = agentModelProviderManager;
    }

    [Authorize]
    public Task<List<AgentModelProviderDefinitionDto>> GetBuiltInListAsync(string? search)
    {
        search = search?.Trim();
        var compareInfo = CultureInfo.CurrentCulture.CompareInfo;

        var definitions = _agentModelProviderManager.GetAllDefinitions()
            .Select(MapToDto)
            .WhereIf(
                !string.IsNullOrEmpty(search),
                x => compareInfo.IndexOf(x.DisplayName, search!, CompareOptions.IgnoreCase) >= 0
                     || compareInfo.IndexOf(x.Id, search!, CompareOptions.IgnoreCase) >= 0
                     || (x.ProtocolKind != null && compareInfo.IndexOf(x.ProtocolKind, search!, CompareOptions.IgnoreCase) >= 0)
            )
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return Task.FromResult(definitions);
    }

    [Authorize]
    public async Task<PagedListDto<AgentModelProviderDefinitionDto>> GetPagedListAsync(PagedListRequestDto input)
    {
        var search = input.Search?.Trim().ToLowerInvariant();

        input.OrderBy ??= nameof(AgentModelProvider.DisplayName);

        var page = await _agentModelProviderRepository.ToPagedListAsync<AgentModelProvider, AgentModelProvider>(
            input,
            query: q => q.WhereIf(
                !string.IsNullOrEmpty(search),
                x => x.DisplayName.ToLower().Contains(search!)
                     || x.Slug.ToLower().Contains(search!)
                     || x.ProtocolKind.ToLower().Contains(search!)
            )
        );

        return new PagedListDto<AgentModelProviderDefinitionDto>(
            page.Items.Select(MapToDto).ToList(),
            page.TotalCount,
            page.PageSize,
            page.PageIndex
        );
    }

    [Authorize(OmniAgentPermissions.ModelProviders.Default)]
    public async Task<AgentModelProviderDefinitionDto> GetAsync(Guid id) =>
        MapToDto(await _agentModelProviderRepository.GetAsync(id));

    [Authorize(OmniAgentPermissions.ModelProviders.Manage)]
    public async Task<AgentModelProviderDefinitionDto> UpsertAsync(AgentModelProviderUpsertDto input)
    {
        var slug = AgentModelProviderValidator.NormalizeSlug(input.Slug);

        if (_agentModelProviderManager.GetDefinition(slug) != null)
        {
            throw new UserFriendlyException(L["ModelProviderSlugReserved"]);
        }

        if (!AgentModelProtocolRules.IsValidProtocol(input.ProtocolKind))
        {
            throw new UserFriendlyException(L["ModelProviderInvalidProtocol"]);
        }

        if (!AgentModelProtocolRules.AreModalitiesSupported(input.ProtocolKind, input.Modalities))
        {
            throw new UserFriendlyException(L["ModelProviderInvalidModalities"]);
        }

        var existingWithSlug = await _agentModelProviderRepository.FirstOrDefaultAsync(x => x.Slug == slug);

        if (existingWithSlug != null && existingWithSlug.Id != input.Id)
        {
            throw new UserFriendlyException(L["ModelProviderSlugExists"]);
        }

        var entity = input.Id.HasValue
            ? await _agentModelProviderRepository.GetAsync(input.Id.Value)
            : new AgentModelProvider();

        entity.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);
        entity.Slug = slug;
        entity.DisplayName = input.DisplayName.Trim();
        entity.Description = input.Description?.Trim();
        entity.ProtocolKind = AgentModelProviderValidator.NormalizeSlug(input.ProtocolKind);
        entity.DefaultEndpoint = input.DefaultEndpoint?.Trim();
        entity.ModelsEndpoint = input.ModelsEndpoint?.Trim();
        entity.Modalities = input.Modalities;
        entity.IsEnabled = input.IsEnabled;
        entity.SupportsFunctionCalling = input.SupportsFunctionCalling;
        entity.SupportsStreaming = input.SupportsStreaming;
        entity.ContextLength = input.ContextLength;

        var fields = input.Fields
            .Where(f => !string.IsNullOrWhiteSpace(f.Name))
            .Select(
                f => new AgentModelProviderFieldDefinition
                {
                    Name = f.Name.Trim(),
                    Modality = f.Modality,
                    Type = string.IsNullOrWhiteSpace(f.Type) ? "string" : f.Type.Trim().ToLowerInvariant(),
                    Label = f.Label?.Trim(),
                    Options = f.Options,
                    Min = f.Min,
                    Max = f.Max,
                    MaxLength = f.MaxLength
                }
            )
            .ToList();

        if (fields.Count > 0)
        {
            entity.ExtraProperties["Fields"] = JsonConvert.SerializeObject(fields);
        }
        else
        {
            entity.ExtraProperties.Remove("Fields");
        }

        if (input.Id.HasValue)
        {
            await _agentModelProviderRepository.UpdateAsync(entity);
        }
        else
        {
            await _agentModelProviderRepository.InsertAsync(entity);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        return MapToDto(entity);
    }

    [Authorize(OmniAgentPermissions.ModelProviders.Manage)]
    public async Task DeleteAsync(Guid id)
    {
        var provider = await _agentModelProviderRepository.GetAsync(id);

        var usageCount = await _agentRepository.CountAsync(
            x => x.ModelConfig.Type == provider.Slug
                 || x.ModelConfig.ImageType == provider.Slug
                 || x.ModelConfig.VideoType == provider.Slug
                 || x.ModelConfig.AudioType == provider.Slug
                 || x.ModelConfig.EmbeddingType == provider.Slug
        );

        if (usageCount > 0)
        {
            throw new UserFriendlyException(L["ModelProviderInUse", usageCount]);
        }

        await _agentModelProviderRepository.DeleteAsync(provider);
        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    private AgentModelProviderDefinitionDto MapToDto(AgentModelProviderDefinition definition) =>
        new()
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
            Fields = MapFields(definition.Fields)
        };

    private AgentModelProviderDefinitionDto MapToDto(AgentModelProvider entity) =>
        new()
        {
            Id = entity.Slug,
            EntityId = entity.Id,
            DisplayName = entity.DisplayName,
            Description = entity.Description,
            Modalities = entity.Modalities,
            ProtocolKind = entity.ProtocolKind,
            DefaultEndpoint = entity.DefaultEndpoint,
            ModelsEndpoint = entity.ModelsEndpoint,
            IsEnabled = entity.IsEnabled,
            IsDbDefined = true,
            SupportsFunctionCalling = entity.SupportsFunctionCalling,
            SupportsStreaming = entity.SupportsStreaming,
            ContextLength = entity.ContextLength,
            Fields = MapFields(DbAgentModelProviderDefinitionResolver.ParseFields(entity))
        };

    private List<AgentModelProviderFieldDto> MapFields(List<AgentModelProviderFieldDefinition> fields)
    {
        var localizer = StringLocalizerFactory.Create<OmniAgentResource>();

        return fields.Select(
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
        ).ToList();
    }
}