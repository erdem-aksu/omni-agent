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
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Localization;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AutomationAppService : OmniAgentAppService, IAutomationAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _agentAutomationRepository;
    private readonly IRepository<AgentRun, Guid> _automationRunRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IAutomationPlanningService _agentAutomationPlanningService;
    private readonly IDistributedEventBus _distributedEventBus;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IAgentDelegationTargetResolver _agentDelegationTargetResolver;

    public AutomationAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> agentAutomationRepository,
        IRepository<AgentRun, Guid> automationRunRepository,
        IStringEncryptionService stringEncryptionService,
        IAutomationPlanningService agentAutomationPlanningService,
        IDistributedEventBus distributedEventBus,
        AgentAccessPolicy agentAccessPolicy,
        IAgentDelegationTargetResolver agentDelegationTargetResolver)
    {
        _agentDelegationTargetResolver = agentDelegationTargetResolver;
        _agentAccessPolicy = agentAccessPolicy;
        _agentRepository = agentRepository;
        _agentAutomationRepository = agentAutomationRepository;
        _automationRunRepository = automationRunRepository;
        _stringEncryptionService = stringEncryptionService;
        _agentAutomationPlanningService = agentAutomationPlanningService;
        _distributedEventBus = distributedEventBus;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationPagedListDto> GetPagedListAsync(AutomationListRequestDto input)
    {
        var includeAllUsers = input.IncludeAllUsers && await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();
        var search = input.Search?.Trim().ToLowerInvariant();

        var query = (await GetAccessibleQueryAsync(includeAllUsers, input.IncludeSystem))
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(input.HasExecution, x => x.LastExecution != null)
            .WhereIf(
                !string.IsNullOrEmpty(search),
                x => x.Name.ToLower().Contains(search!)
                     || (x.Description != null && x.Description.ToLower().Contains(search!))
                     || x.Agent.Name.ToLower().Contains(search!)
            );

        var activeCounts = (await AsyncExecuter.ToListAsync(
            query.GroupBy(x => x.IsActive).Select(g => new { IsActive = g.Key, Count = g.Count() })
        )).ToDictionary(x => x.IsActive, x => x.Count);

        var page = await query
            .WhereIf(input.IsActive.HasValue, x => x.IsActive == input.IsActive)
            .ToPagedListAsync<Automation, Automation>(
                input,
                AsyncExecuter,
                query: q => q.OrderBy(x => x.Agent.Name).ThenBy(x => x.Name)
            );

        var items = page.Items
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

        return new AutomationPagedListDto(items, page.TotalCount, page.PageSize, page.PageIndex)
        {
            ActiveCount = activeCounts.GetValueOrDefault(true),
            PausedCount = activeCounts.GetValueOrDefault(false)
        };
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetAgentSelectListAsync(AutomationAgentSelectRequestDto input)
    {
        var includeAllUsers = input.IncludeAllUsers && await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        var agents = (await GetAccessibleQueryAsync(includeAllUsers, input.IncludeSystem))
            .Select(x => x.Agent)
            .Distinct();

        return await ToAgentSelectListAsync(agents, input);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetTargetAgentSelectListAsync(GridPagedResultRequestDto input) =>
        await ToAgentSelectListAsync(await GetTargetAgentQueryAsync(), input);

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<NameValueDto<Guid>>> GetDelegationTargetAgentsAsync()
    {
        var allowedAgentIds = await _agentDelegationTargetResolver.GetAllowedAgentIdsAsync(CurrentUser.GetId());

        if (allowedAgentIds.Count == 0)
        {
            return [];
        }

        var targetAgentIds = await AsyncExecuter.ToListAsync(
            (await _agentAutomationRepository.GetQueryableAsync())
            .Where(x => allowedAgentIds.Contains(x.AgentId))
            .Where(
                x => x.IsActive
                     && x.Type == AutomationType.EventTriggered
                     && x.TriggerEventName == "AgentTaskReceived"
            )
            .Select(x => x.AgentId)
            .Distinct()
        );

        if (targetAgentIds.Count == 0)
        {
            return [];
        }

        var agents = await _agentRepository.GetListAsync(x => targetAgentIds.Contains(x.Id));

        return agents
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new NameValueDto<Guid>(x.Name, x.Id))
            .ToList();
    }

    private Task<GridPagedResultDto<NameValueDto<Guid>>> ToAgentSelectListAsync(
        IQueryable<Agent> agents,
        GridPagedResultRequestDto input) =>
        agents.ToPagedResultAsync<NameValueDto<Guid>>(
            input,
            AsyncExecuter,
            AppObjectMapper,
            q => q.OrderBy(x => x.Name).ThenBy(x => x.Value)
        );

    private async Task<IQueryable<Agent>> GetTargetAgentQueryAsync()
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Delegate);

        return (await _agentRepository.GetQueryableAsync())
            .Where(x => access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id));
    }

    private async Task<IQueryable<Automation>> GetAccessibleQueryAsync(bool includeAllUsers, bool includeSystem)
    {
        var userId = CurrentUser.GetId();

        var sharedAgentIds = !includeAllUsers
            ? (await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.View)).SharedAgentIds
            : [];

        return (await _agentAutomationRepository.WithDetailsAsync(x => x.Agent))
            .Where(x => includeAllUsers || x.Agent.UserId == userId || sharedAgentIds.Contains(x.AgentId))
            .WhereIf(!includeSystem, x => !x.IsSystem);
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

            await ValidateDelegationStepsAsync(existing.AgentId, input.Automation.Steps);
            AutomationMerger.MapToExisting(ObjectMapper, input.Automation, existing);

            await _agentAutomationRepository.UpdateAsync(existing, autoSave: true);

            return ToEditDto(existing, existing.Agent.Name);
        }

        var agent = await AsyncExecuter.FirstOrDefaultAsync((await GetTargetAgentQueryAsync()).Where(x => x.Id == input.AgentId))
                    ?? throw new EntityNotFoundException(typeof(Agent), input.AgentId);

        await ValidateDelegationStepsAsync(agent.Id, input.Automation.Steps);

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

        if (input.Steps != null)
        {
            CollectionMerger.MergeByKey(
                automation.Steps,
                input.Steps,
                x => x.Order,
                x => x.Order,
                (source, destination) => ObjectMapper.Map(source, destination),
                source => ObjectMapper.Map<AutomationStepUpdateForClientDto, AutomationStep>(source)
            );
        }

        await _agentAutomationRepository.UpdateAsync(automation, autoSave: true);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ApprovePlanAsync(Guid id)
    {
        var access = await GetTriggerAccessAsync();
        var automation = await _agentAutomationRepository.GetAsync(
            x => x.Id == id
                 && (access.CanAccessAll || x.Agent.UserId == access.UserId || access.SharedAgentIds.Contains(x.AgentId))
        );

        if (automation.Status != AutomationStatus.AwaitingPlanApproval)
        {
            return;
        }

        automation.Status = automation.Type is AutomationType.Scheduled or AutomationType.Manual
            ? AutomationStatus.Pending
            : AutomationStatus.InProgress;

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

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var automation = await PrepareTriggerAsync(await GetTriggerAccessAsync(), input.AutomationId, manualOnly: true);

        await _distributedEventBus.PublishAsync(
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
    public async Task RerunAsync(Guid runId)
    {
        var access = await GetTriggerAccessAsync();
        var run = await GetTriggerableRunAsync(access, runId);

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var automation = await PrepareTriggerAsync(access, run.AutomationId, manualOnly: false);

        await _distributedEventBus.PublishAsync(
            new AutomationRerunEventData
            {
                AgentId = automation.AgentId,
                AutomationId = automation.Id,
                TriggerEventName = run.TriggerEventName,
                EventData = WithoutMaskedValues(run.TriggerEventData),
                Parameters = WithoutMaskedValues(run.TriggerParameters)
            },
            false
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ResumeAsync(Guid runId)
    {
        var access = await GetTriggerAccessAsync();
        var run = await GetTriggerableRunAsync(access, runId, includeSteps: true);

        if (!run.Status.IsResumable())
        {
            throw new UserFriendlyException(L["RunCannotBeResumed"]);
        }

        var steps = run.Steps
            .Where(x => x.Status == AgentStepStatus.Completed || x.SideEffectCompleted)
            .OrderBy(x => x.Order)
            .Select(
                x => new AutomationStepResumeData
                {
                    Order = x.Order,
                    Success = x.Status == AgentStepStatus.Completed,
                    Result = x.OutputSummary,
                    ErrorMessage = x.ErrorMessage,
                    Duration = x.Duration ?? TimeSpan.Zero,
                    RetryCount = x.RetryCount,
                    SideEffectCompleted = x.SideEffectCompleted
                }
            )
            .ToList();

        if (!steps.Any(x => x.Success))
        {
            throw new UserFriendlyException(L["RunHasNoCompletedStep"]);
        }

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var automation = await PrepareTriggerAsync(access, run.AutomationId, manualOnly: false);

        // The resumed run keeps the parent's trigger input but starts with a fresh timeout and budget,
        // because it only performs the remaining steps and the parent's consumed time and tokens are not tracked per step.
        await _distributedEventBus.PublishAsync(
            new AutomationResumeEventData
            {
                AgentId = automation.AgentId,
                AutomationId = automation.Id,
                ParentRunId = run.Id,
                TriggerEventName = run.TriggerEventName,
                EventData = WithoutMaskedValues(run.TriggerEventData),
                Parameters = WithoutMaskedValues(run.TriggerParameters),
                Steps = steps
            },
            false
        );
    }

    // Runs stored before trigger values were kept intact hold masked placeholders, which must not be replayed as if they were real input.
    private static Dictionary<string, string?> WithoutMaskedValues(Dictionary<string, string?> values) =>
        values
            .Where(x => x.Value == null || !x.Value.Contains("[REDACTED:", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(x => x.Key, x => x.Value);

    private async Task<TriggerAccess> GetTriggerAccessAsync()
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Run);

        return new TriggerAccess(access.CanAccessAll, userId, access.SharedAgentIds);
    }

    // Runs are owner-only, so the run's agent must be accessible before its stored trigger data is replayed.
    private async Task<AgentRun> GetTriggerableRunAsync(TriggerAccess access, Guid runId, bool includeSteps = false)
    {
        var query =
            from run in await _automationRunRepository.GetQueryableAsync()
            join agent in await _agentRepository.GetQueryableAsync() on run.AgentId equals agent.Id
            where run.Id == runId
                  && (access.CanAccessAll || agent.UserId == access.UserId || access.SharedAgentIds.Contains(agent.Id))
            select run;

        if (includeSteps)
        {
            query = query.Include(x => x.Steps);
        }

        return await AsyncExecuter.FirstOrDefaultAsync(query)
               ?? throw new EntityNotFoundException(typeof(AgentRun), runId);
    }

    private async Task<Automation> PrepareTriggerAsync(TriggerAccess access, Guid automationId, bool manualOnly)
    {
        var automation = await _agentAutomationRepository.GetAsync(
            x => x.Id == automationId
                 && (access.CanAccessAll || x.Agent.UserId == access.UserId || access.SharedAgentIds.Contains(x.AgentId))
                 && (!manualOnly || x.Type == AutomationType.Manual)
                 && x.IsActive
        );

        if (automation.Status == AutomationStatus.AwaitingPlanApproval)
        {
            throw new UserFriendlyException(L["AutomationPlanAwaitingApproval"]);
        }

        if (automation.Type == AutomationType.Manual)
        {
            automation.Status = AutomationStatus.Pending;

            await _agentAutomationRepository.UpdateAsync(automation, autoSave: true);
        }

        return automation;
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

    private async Task ValidateDelegationStepsAsync(Guid agentId, List<AutomationStepUpsertDto> steps)
    {
        var delegationSteps = steps.Where(x => x.ExecutionType == AutomationStepExecutionType.DelegateToAgent).ToList();

        if (delegationSteps.Count == 0)
        {
            return;
        }

        var userId = CurrentUser.GetId();

        foreach (var step in delegationSteps)
        {
            var targetValue = step.Parameters
                .FirstOrDefault(x => x.Name == AutomationStepParameterNames.DelegateTargetAgentId)
                ?.Value;

            if (!Guid.TryParse(targetValue, out var targetAgentId))
            {
                throw new UserFriendlyException(L["DelegateTargetRequired"]);
            }

            if (targetAgentId == agentId)
            {
                throw new UserFriendlyException(L["DelegateTargetSelf"]);
            }

            await _agentDelegationTargetResolver.EnsureCanDelegateAsync(userId, targetAgentId);
        }
    }

    private async Task<Automation> GetAccessibleAutomationAsync(Guid id, bool forWrite)
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(
            userId,
            forWrite ? ResourceCapability.Edit : ResourceCapability.ReadData
        );

        var query = (await _agentAutomationRepository.WithDetailsAsync(x => x.Agent))
            .Where(
                x => x.Id == id
                     && (access.CanAccessAll || x.Agent.UserId == userId || access.SharedAgentIds.Contains(x.AgentId))
            );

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

    private sealed record TriggerAccess(bool CanAccessAll, Guid UserId, List<Guid> SharedAgentIds);
}