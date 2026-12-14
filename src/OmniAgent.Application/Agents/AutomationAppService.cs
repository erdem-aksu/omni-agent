using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Planning;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Localization;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AutomationAppService : OmniAgentAppService, IAutomationAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _agentAutomationRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IAutomationPlanningService _agentAutomationPlanningService;
    private readonly ILocalEventBus _localEventBus;
    private readonly AgentShareAccessChecker _agentShareAccessChecker;

    public AutomationAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> agentAutomationRepository,
        IStringEncryptionService stringEncryptionService,
        IAutomationPlanningService agentAutomationPlanningService,
        ILocalEventBus localEventBus,
        AgentShareAccessChecker agentShareAccessChecker)
    {
        _agentShareAccessChecker = agentShareAccessChecker;
        _agentRepository = agentRepository;
        _agentAutomationRepository = agentAutomationRepository;
        _stringEncryptionService = stringEncryptionService;
        _agentAutomationPlanningService = agentAutomationPlanningService;
        _localEventBus = localEventBus;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<ManagedAutomationSummaryDto>> GetListAsync(AutomationListRequestDto input)
    {
        var includeAllUsers = input.IncludeAllUsers && await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        var sharedAgentIds = !includeAllUsers && input.IncludeShared
            ? await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId)
            : [];

        var query = (await _agentAutomationRepository.WithDetailsAsync(x => x.Agent))
            .Where(x => includeAllUsers || x.Agent.UserId == userId || sharedAgentIds.Contains(x.AgentId))
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(!input.IncludeSystem, x => !x.IsSystem);

        var automations = await AsyncExecuter.ToListAsync(query);

        return automations
            .OrderBy(x => x.Agent.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(
                x => new ManagedAutomationSummaryDto
                {
                    Id = x.Id,
                    AgentId = x.AgentId,
                    AgentName = x.Agent.Name,
                    Name = x.Name,
                    Description = x.Description,
                    Type = x.Type,
                    IsActive = x.IsActive,
                    IsSystem = x.IsSystem,
                    Status = x.Status,
                    Cron = x.Cron,
                    TriggerEventName = x.TriggerEventName,
                    StepCount = x.Steps.Count,
                    LastExecution = x.LastExecution,
                    NextExecution = x.NextExecution,
                    IsShared = !includeAllUsers && x.Agent.UserId != userId
                }
            )
            .ToList();
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationEditDto> GetForEditAsync(Guid id)
    {
        var automation = await GetAccessibleAutomationAsync(id, forWrite: false);

        return ToEditDto(automation, automation.Agent.Name);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationEditDto> SaveAsync(AutomationSaveDto input)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        if (input.Automation.Id is { } id)
        {
            var existing = await GetAccessibleAutomationAsync(id, forWrite: true);

            AutomationMerger.MapToExisting(ObjectMapper, input.Automation, existing);

            await _agentAutomationRepository.UpdateAsync(existing, autoSave: true);

            return ToEditDto(existing, existing.Agent.Name);
        }

        var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();
        var agent = await _agentRepository.GetAsync(x => x.Id == input.AgentId && (canManageAgents || x.UserId == userId));

        var created = AutomationMerger.Create(ObjectMapper, input.Automation);
        created.AgentId = agent.Id;

        await _agentAutomationRepository.InsertAsync(created, autoSave: true);

        return ToEditDto(created, agent.Name);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task DeleteAsync(Guid id)
    {
        var automation = await GetAccessibleAutomationAsync(id, forWrite: true);

        if (automation.IsSystem)
        {
            throw new UserFriendlyException(L["SystemAutomationCannotBeDeleted"]);
        }

        await _agentAutomationRepository.DeleteAsync(automation);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task UpdateAutomationForClientAsync(AutomationUpdateForClientDto input)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var automation = await _agentAutomationRepository.GetAsync(input.Id);

        CheckCallerAgent(automation.AgentId);

        ObjectMapper.Map(input, automation);

        CollectionMerger.MergeByKey(
            automation.Steps,
            input.Steps,
            x => x.Order,
            x => x.Order,
            (source, destination) => ObjectMapper.Map(source, destination),
            source => ObjectMapper.Map<AutomationStepUpdateForClientDto, AutomationStep>(source)
        );

        await _agentAutomationRepository.UpdateAsync(automation, autoSave: true);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task TriggerManualAutomationAsync(TriggerManualAutomationRequestDto input)
    {
        var transformedParameters = new Dictionary<string, string>();
        foreach (var paramDto in input.Parameters)
        {
            using (CultureHelper.Use(CultureInfo.InvariantCulture))
            {
                transformedParameters[paramDto.Name.Underscore().Pascalize()] = paramDto.Value;
            }
        }

        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();
        var sharedAgentIds = hasPermission ? [] : await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId);

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var automation = await _agentAutomationRepository.GetAsync(
            x => x.Id == input.AutomationId
                 && (hasPermission || x.Agent.UserId == userId || sharedAgentIds.Contains(x.AgentId))
                 && x.Type == AutomationType.Manual
                 && x.IsActive
        );

        automation.Status = AutomationStatus.Pending;

        await _agentAutomationRepository.UpdateAsync(automation, autoSave: true);

        await _localEventBus.PublishAsync(
            new AutomationManualTriggerEventData
            {
                AgentId = automation.AgentId,
                AutomationId = automation.Id,
                Parameters = transformedParameters
            },
            false
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationGenerateStepsResultDto> GenerateStepsWithAiAsync(AutomationGenerateStepsDto input)
    {
        var dto = ObjectMapper.Map<AutomationGenerateStepsDto, AgentDto>(input);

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

        var steps = await _agentAutomationPlanningService.GenerateStepsAsync(
            input.AutomationDescription,
            input.AutomationType,
            input.StepMode,
            input.TriggerEventName,
            dto
        );

        return new AutomationGenerateStepsResultDto
        {
            Steps = steps
        };
    }

    private async Task<Automation> GetAccessibleAutomationAsync(Guid id, bool forWrite)
    {
        var canAccessAllUsers = await AuthorizationService.IsGrantedAsync(
            forWrite ? OmniAgentPermissions.Agents.Upsert : OmniAgentPermissions.Agents.Default
        );
        var userId = CurrentUser.GetId();

        var query = (await _agentAutomationRepository.WithDetailsAsync(x => x.Agent))
            .Where(x => x.Id == id && (canAccessAllUsers || x.Agent.UserId == userId));

        return await AsyncExecuter.FirstOrDefaultAsync(query)
               ?? throw new EntityNotFoundException(typeof(Automation), id);
    }

    private AutomationEditDto ToEditDto(Automation automation, string agentName) => new()
    {
        AgentId = automation.AgentId,
        AgentName = agentName,
        IsSystem = automation.IsSystem,
        Automation = ObjectMapper.Map<Automation, AutomationUpsertDto>(automation)
    };
}