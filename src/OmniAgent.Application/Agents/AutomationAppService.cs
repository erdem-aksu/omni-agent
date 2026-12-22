using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Planning;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Localization;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AutomationAppService : OmniAgentAppService, IAutomationAppService
{
    private const string TaskReceivedEventName = "AgentTaskReceived";

    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<Automation, Guid> _agentAutomationRepository;
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IAutomationRunStarter _runStarter;
    private readonly IDistributedEventBus _distributedEventBus;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IAutomationPlanningService _agentAutomationPlanningService;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IAgentDelegationTargetResolver _agentDelegationTargetResolver;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly AgentPluginManager _agentPluginManager;

    public AutomationAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<Automation, Guid> agentAutomationRepository,
        IRepository<AutomationRun, Guid> automationRunRepository,
        IAutomationRunStarter runStarter,
        IDistributedEventBus distributedEventBus,
        IStringEncryptionService stringEncryptionService,
        IAutomationPlanningService agentAutomationPlanningService,
        AgentAccessPolicy agentAccessPolicy,
        IAgentDelegationTargetResolver agentDelegationTargetResolver,
        IAutomationTargetAccessChecker targetAccessChecker,
        AgentPluginManager agentPluginManager)
    {
        _agentPluginManager = agentPluginManager;
        _agentRepository = agentRepository;
        _agentPluginRepository = agentPluginRepository;
        _agentAutomationRepository = agentAutomationRepository;
        _automationRunRepository = automationRunRepository;
        _runStarter = runStarter;
        _distributedEventBus = distributedEventBus;
        _stringEncryptionService = stringEncryptionService;
        _agentAutomationPlanningService = agentAutomationPlanningService;
        _agentAccessPolicy = agentAccessPolicy;
        _agentDelegationTargetResolver = agentDelegationTargetResolver;
        _targetAccessChecker = targetAccessChecker;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationPagedListDto> GetPagedListAsync(AutomationListRequestDto input)
    {
        var includeAllUsers = input.IncludeAllUsers && await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();
        var search = input.Search?.Trim().ToLowerInvariant();

        var query = (await _agentAutomationRepository.GetQueryableAsync())
            .Where(x => includeAllUsers || x.UserId == userId)
            .WhereIf(input.HasExecution, x => x.LastExecution != null)
            .WhereIf(
                !string.IsNullOrEmpty(search),
                x => x.Name.ToLower().Contains(search!)
                     || (x.Description != null && x.Description.ToLower().Contains(search!))
            );

        IReadOnlyList<Automation> items;
        int totalCount;
        int activeCount;
        int pausedCount;

        if (input.TargetAgentId.HasValue)
        {
            var targetAgentId = input.TargetAgentId.Value;
            var matching = (await AsyncExecuter.ToListAsync(query))
                .Where(x => x.Steps.Any(s => s.TargetAgentId == targetAgentId))
                .ToList();

            activeCount = matching.Count(x => x.IsActive);
            pausedCount = matching.Count(x => !x.IsActive);

            var filtered = matching
                .WhereIf(input.IsActive.HasValue, x => x.IsActive == input.IsActive!.Value)
                .OrderBy(x => x.Name)
                .ToList();

            totalCount = filtered.Count;
            items = filtered.Skip(input.PageIndex * input.PageSize).Take(input.PageSize).ToList();
        }
        else
        {
            var activeCounts = (await AsyncExecuter.ToListAsync(
                query.GroupBy(x => x.IsActive).Select(g => new { IsActive = g.Key, Count = g.Count() })
            )).ToDictionary(x => x.IsActive, x => x.Count);

            activeCount = activeCounts.GetValueOrDefault(true);
            pausedCount = activeCounts.GetValueOrDefault(false);

            var page = await query
                .WhereIf(input.IsActive.HasValue, x => x.IsActive == input.IsActive)
                .ToPagedListAsync<Automation, Automation>(
                    input,
                    AsyncExecuter,
                    query: q => q.OrderBy(x => x.Name)
                );

            totalCount = page.TotalCount;
            items = page.Items;
        }

        var targetAgentIds = items.SelectMany(x => x.GetTargetAgentIds()).Distinct().ToList();
        var agentNames = targetAgentIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _agentRepository.GetListAsync(x => targetAgentIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);

        return new AutomationPagedListDto(
            items.Select(
                    x => new ManagedAutomationSummaryDto
                    {
                        Id = x.Id,
                        UserId = x.UserId,
                        Name = x.Name,
                        Description = x.Description,
                        Type = x.Type,
                        IsActive = x.IsActive,
                        Status = x.Status,
                        Cron = x.Cron,
                        TriggerEventName = x.TriggerEventName,
                        StepCount = x.Steps.Count,
                        LastExecution = x.LastExecution,
                        NextExecution = x.NextExecution,
                        TargetAgents = x.GetTargetAgentIds()
                            .Select(id => new AutomationTargetAgentDto { Id = id, Name = agentNames.GetValueOrDefault(id, id.ToString()) })
                            .ToList()
                    }
                )
                .ToList(),
            totalCount,
            input.PageSize,
            input.PageIndex
        )
        {
            ActiveCount = activeCount,
            PausedCount = pausedCount
        };
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetTargetAgentSelectListAsync(GridPagedResultRequestDto input) =>
        await ToAgentSelectListAsync(await GetTargetAgentQueryAsync(), input);

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<AutomationDto>> GetForAgentAsync(Guid agentId)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        var automations = (await AsyncExecuter.ToListAsync(
                (await _agentAutomationRepository.GetQueryableAsync())
                .WhereIf(!hasPermission, x => x.UserId == userId)
                .OrderBy(x => x.Name)
            ))
            .Where(x => x.GetTargetAgentIds().Contains(agentId))
            .ToList();

        return automations
            .Select(x => ObjectMapper.Map<Automation, AutomationDto>(x))
            .ToList();
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<NameValueDto<Guid>>> GetDelegationTargetAgentsAsync()
    {
        var allowedAgentIds = await _agentDelegationTargetResolver.GetAllowedAgentIdsAsync(CurrentUser.GetId());

        if (allowedAgentIds.Count == 0)
        {
            return [];
        }

        var taskReceivedAutomations = await _agentAutomationRepository.GetListAsync(
            x => x.IsActive
                 && x.Type == AutomationType.EventTriggered
                 && x.TriggerEventName == TaskReceivedEventName
        );

        var taskPluginName = _agentPluginManager.FindEvent(TaskReceivedEventName)?.Plugin.Name ?? string.Empty;

        var messagingPlugins = await _agentPluginRepository.GetListAsync(
            x => x.IsEnabled
                 && x.PluginName == taskPluginName
                 && allowedAgentIds.Contains(x.AgentId)
        );

        var targetAgentIds = taskReceivedAutomations
            .SelectMany(x => x.GetTargetAgentIds())
            .Concat(messagingPlugins.Select(x => x.AgentId))
            .Where(allowedAgentIds.Contains)
            .Distinct()
            .ToList();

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
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Run);

        return (await _agentRepository.GetQueryableAsync())
            .Where(x => access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id));
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationUpsertDto> GetForEditAsync(Guid id)
    {
        var automation = await GetAccessibleAutomationAsync(id, forWrite: false);

        return ToEditDto(automation);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationUpsertDto> SaveAsync(AutomationSaveDto input)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        if (input.Automation.Id is { } id)
        {
            var existing = await GetAccessibleAutomationAsync(id, forWrite: true);

            await ValidateTargetAccessAsync(existing.UserId, input.Automation.Steps);
            await ValidateDelegationStepsAsync(input.Automation.Steps);
            AutomationMerger.MapToExisting(ObjectMapper, input.Automation, existing);

            await _agentAutomationRepository.UpdateAsync(existing, autoSave: true);

            return ToEditDto(existing);
        }

        var userId = CurrentUser.GetId();

        await ValidateTargetAccessAsync(userId, input.Automation.Steps);
        await ValidateDelegationStepsAsync(input.Automation.Steps);

        var created = AutomationMerger.Create(ObjectMapper, input.Automation);
        created.UserId = userId;

        await _agentAutomationRepository.InsertAsync(created, autoSave: true);

        return ToEditDto(created);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task DeleteAsync(Guid id)
    {
        var automation = await GetAccessibleAutomationAsync(id, forWrite: true);

        await _agentAutomationRepository.DeleteAsync(automation);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ApprovePlanAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var canManageAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var automation = await _agentAutomationRepository.GetAsync(
            x => x.Id == id && (canManageAll || x.UserId == userId)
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
        var transformedParameters = new Dictionary<string, string?>();
        foreach (var paramDto in input.Parameters)
        {
            using (CultureHelper.Use(CultureInfo.InvariantCulture))
            {
                transformedParameters[paramDto.Name.Underscore().Pascalize()] = paramDto.Value;
            }
        }

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var access = await GetTriggerAccessAsync();
        var automation = await PrepareTriggerAsync(access, input.AutomationId, manualOnly: true);

        await _targetAccessChecker.CheckAsync(access.UserId, automation.GetTargetAgentIds());

        await StartRunAsync(
            new AutomationRunStartInput
            {
                Automation = automation,
                TriggerType = AutomationType.Manual,
                TriggerParameters = transformedParameters,
                CapacityPolicy = RunCapacityPolicy.Counted
            }
        );

        await MarkTriggeredAsync(automation, recordExecution: true);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<AutomationRunDto>> GetRunsAsync(AutomationRunListRequestDto input)
    {
        var automation = await GetAccessibleAutomationAsync(input.AutomationId, forWrite: false);

        var page = await (await _automationRunRepository.WithDetailsAsync(x => x.Steps))
            .Where(x => x.AutomationId == automation.Id)
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status)
            .ToPagedListAsync<AutomationRun, AutomationRun>(
                input,
                AsyncExecuter,
                query: q => q.OrderByDescending(x => x.StartTime).ThenByDescending(x => x.Id)
            );

        var items = page.Items.Select(ToRunDto).ToList();

        return new PagedListDto<AutomationRunDto>(items, page.TotalCount, page.PageSize, page.PageIndex);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationRunDto> GetRunAsync(Guid id)
    {
        var run = await GetAutomationRunAsync(id, includeSteps: true);

        await AuthorizeRunAsync(run, forWrite: false);

        return ToRunDto(run);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task RerunAsync(Guid runId)
    {
        var access = await GetTriggerAccessAsync();
        var run = await GetAutomationRunAsync(runId);

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        if (run.AutomationId is not { } rerunAutomationId)
        {
            throw new UserFriendlyException(L["ChatRunCannotBeReplayed"]);
        }

        var automation = await PrepareTriggerAsync(access, rerunAutomationId, manualOnly: false);

        await StartRunAsync(
            new AutomationRunStartInput
            {
                Automation = automation,
                TriggerType = automation.Type,
                TriggerEventName = run.TriggerEventName,
                TriggerEventData = WithoutMaskedValues(run.TriggerEventData),
                TriggerParameters = WithoutMaskedValues(run.TriggerParameters),
                CapacityPolicy = RunCapacityPolicy.Counted
            }
        );

        await MarkTriggeredAsync(automation, recordExecution: false);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task ResumeAsync(Guid runId)
    {
        var access = await GetTriggerAccessAsync();
        var run = await GetAutomationRunAsync(runId, includeSteps: true);

        if (!run.Status.IsResumable())
        {
            throw new UserFriendlyException(L["RunCannotBeResumed"]);
        }

        var steps = run.Steps
            .Where(x => x.Status == AutomationStepStatus.Completed || x.SideEffectCompleted)
            .OrderBy(x => x.Order)
            .Select(
                x => new AutomationStepResumeData
                {
                    Order = x.Order,
                    Success = x.Status == AutomationStepStatus.Completed,
                    Result = x.Result,
                    ErrorMessage = x.ErrorMessage,
                    Duration = x.Duration ?? TimeSpan.Zero,
                    RetryCount = x.AttemptCount,
                    SideEffectCompleted = x.SideEffectCompleted
                }
            )
            .ToList();

        if (!steps.Any(x => x.Success))
        {
            throw new UserFriendlyException(L["RunHasNoCompletedStep"]);
        }

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        if (run.AutomationId is not { } resumeAutomationId)
        {
            throw new UserFriendlyException(L["ChatRunCannotBeReplayed"]);
        }

        var automation = await PrepareTriggerAsync(access, resumeAutomationId, manualOnly: false);

        // The resumed run keeps the parent's trigger input but starts with a fresh timeout and budget,
        // because it only performs the remaining steps and the parent's consumed time and tokens are not tracked per step.
        await StartRunAsync(
            new AutomationRunStartInput
            {
                Automation = automation,
                TriggerType = automation.Type,
                ParentRunId = run.Id,
                TriggerEventName = run.TriggerEventName,
                TriggerEventData = WithoutMaskedValues(run.TriggerEventData),
                TriggerParameters = WithoutMaskedValues(run.TriggerParameters),
                ResumedSteps = steps,
                CapacityPolicy = RunCapacityPolicy.Counted
            }
        );

        await MarkTriggeredAsync(automation, recordExecution: false);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task CancelRunAsync(Guid runId)
    {
        var run = await GetAutomationRunAsync(runId);

        await AuthorizeRunAsync(run, forWrite: true);

        await _distributedEventBus.PublishAsync(new AutomationRunCancelEventData { AutomationRunId = run.Id }, false);
    }

    private async Task AuthorizeRunAsync(AutomationRun run, bool forWrite)
    {
        if (run.AutomationId is { } automationId)
        {
            await GetAccessibleAutomationAsync(automationId, forWrite);

            return;
        }

        if (run.OwnerUserId != CurrentUser.GetId())
        {
            throw new AbpAuthorizationException(L["ChatRunAccessDenied"]);
        }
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

    private async Task<AutomationRun> GetAutomationRunAsync(Guid id, bool includeSteps = false)
    {
        var query = includeSteps
            ? (await _automationRunRepository.WithDetailsAsync(x => x.Steps)).Where(x => x.Id == id)
            : (await _automationRunRepository.GetQueryableAsync()).Where(x => x.Id == id);

        return await AsyncExecuter.FirstOrDefaultAsync(query)
               ?? throw new EntityNotFoundException(typeof(AutomationRun), id);
    }

    private AutomationRunDto ToRunDto(AutomationRun run)
    {
        var dto = ObjectMapper.Map<AutomationRun, AutomationRunDto>(run);

        dto.Steps = run.Steps
            .Select(ObjectMapper.Map<AutomationStepRun, AutomationStepRunDto>)
            .OrderBy(x => x.Order)
            .ToList();
        dto.CanResume = dto.Status.IsResumable() && dto.Steps.Any(x => x.Status == AutomationStepStatus.Completed);

        return dto;
    }

    private async Task<Automation> PrepareTriggerAsync(TriggerAccess access, Guid automationId, bool manualOnly)
    {
        var automation = await _agentAutomationRepository.GetAsync(
            x => x.Id == automationId
                 && (!manualOnly || x.Type == AutomationType.Manual)
                 && x.IsActive
        );

        if (!access.CanAccessAll && automation.UserId != access.UserId)
        {
            var isSharedTarget = automation.GetTargetAgentIds().Any(id => access.SharedAgentIds.Contains(id));

            if (!isSharedTarget)
            {
                throw new EntityNotFoundException(typeof(Automation), automationId);
            }

            try
            {
                await _targetAccessChecker.CheckAsync(access.UserId, automation.GetTargetAgentIds());
            }
            catch (Exception ex) when (ex is not EntityNotFoundException)
            {
                throw new EntityNotFoundException(typeof(Automation), automationId);
            }
        }

        if (automation.Status == AutomationStatus.AwaitingPlanApproval)
        {
            throw new UserFriendlyException(L["AutomationPlanAwaitingApproval"]);
        }

        return automation;
    }

    private async Task MarkTriggeredAsync(Automation automation, bool recordExecution)
    {
        if (!recordExecution && automation.Type != AutomationType.Manual)
        {
            return;
        }

        if (automation.Type == AutomationType.Manual)
        {
            automation.Status = AutomationStatus.Pending;
        }

        if (recordExecution)
        {
            automation.LastExecution = Clock.Now;
        }

        await _agentAutomationRepository.UpdateAsync(automation, autoSave: true);
    }

    private async Task StartRunAsync(AutomationRunStartInput input)
    {
        var result = await _runStarter.TryStartAsync(input);

        if (result.Run == null)
        {
            throw new UserFriendlyException(GetStartFailureMessage(result.FailureReason));
        }
    }

    private string GetStartFailureMessage(AutomationRunStartFailureReason? reason) =>
        reason switch
        {
            AutomationRunStartFailureReason.NoSteps => L["AutomationHasNoSteps"],
            AutomationRunStartFailureReason.MissingTargetAgent => L["AutomationHasNoTargetAgent"],
            AutomationRunStartFailureReason.TargetAgentNotFound => L["AutomationTargetAgentNotFound"],
            AutomationRunStartFailureReason.OwnerCannotAccessTargetAgent => L["AutomationOwnerCannotAccessTargetAgent"],
            _ => L["AutomationCouldNotBeStarted"]
        };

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
                dto.ModelConfig.ApiKey = ResolveSecret(dto.ModelConfig.ApiKey, entity.ModelConfig.ApiKey);
                dto.ModelConfig.ApiSecret = ResolveSecret(dto.ModelConfig.ApiSecret, entity.ModelConfig.ApiSecret);
            }

            if (dto.ModelConfig.ImageType == entity.ModelConfig.ImageType)
            {
                dto.ModelConfig.ImageApiKey = ResolveSecret(dto.ModelConfig.ImageApiKey, entity.ModelConfig.ImageApiKey);
                dto.ModelConfig.ImageApiSecret = ResolveSecret(dto.ModelConfig.ImageApiSecret, entity.ModelConfig.ImageApiSecret);
            }

            if (dto.ModelConfig.VideoType == entity.ModelConfig.VideoType)
            {
                dto.ModelConfig.VideoApiKey = ResolveSecret(dto.ModelConfig.VideoApiKey, entity.ModelConfig.VideoApiKey);
                dto.ModelConfig.VideoApiSecret = ResolveSecret(dto.ModelConfig.VideoApiSecret, entity.ModelConfig.VideoApiSecret);
            }

            if (dto.ModelConfig.AudioType == entity.ModelConfig.AudioType)
            {
                dto.ModelConfig.AudioApiKey = ResolveSecret(dto.ModelConfig.AudioApiKey, entity.ModelConfig.AudioApiKey);
                dto.ModelConfig.AudioApiSecret = ResolveSecret(dto.ModelConfig.AudioApiSecret, entity.ModelConfig.AudioApiSecret);
            }

            if (dto.ModelConfig.EmbeddingType == entity.ModelConfig.EmbeddingType)
            {
                dto.ModelConfig.EmbeddingApiKey = ResolveSecret(dto.ModelConfig.EmbeddingApiKey, entity.ModelConfig.EmbeddingApiKey);
                dto.ModelConfig.EmbeddingApiSecret = ResolveSecret(dto.ModelConfig.EmbeddingApiSecret, entity.ModelConfig.EmbeddingApiSecret);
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

    private string? ResolveSecret(string? value, string? storedValue) =>
        string.IsNullOrEmpty(value) ? _stringEncryptionService.Decrypt(storedValue) : value;

    private async Task ValidateTargetAccessAsync(Guid userId, List<AutomationStepUpsertDto> steps) =>
        await _targetAccessChecker.CheckAsync(
            userId,
            steps.Where(x => x.TargetAgentId.HasValue).Select(x => x.TargetAgentId!.Value).Distinct().ToList()
        );

    private async Task ValidateDelegationStepsAsync(List<AutomationStepUpsertDto> steps)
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

            if (targetAgentId == step.TargetAgentId)
            {
                throw new UserFriendlyException(L["DelegateTargetSelf"]);
            }

            await _agentDelegationTargetResolver.EnsureCanDelegateAsync(userId, targetAgentId);
        }
    }

    private async Task<Automation> GetAccessibleAutomationAsync(Guid id, bool forWrite)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(
            forWrite ? OmniAgentPermissions.Agents.Upsert : OmniAgentPermissions.Agents.Default
        );

        var query = (await _agentAutomationRepository.GetQueryableAsync())
            .Where(x => x.Id == id && (hasPermission || x.UserId == userId));

        return await AsyncExecuter.FirstOrDefaultAsync(query)
               ?? throw new EntityNotFoundException(typeof(Automation), id);
    }

    private AutomationUpsertDto ToEditDto(Automation automation) => ObjectMapper.Map<Automation, AutomationUpsertDto>(automation);

    private sealed record TriggerAccess(bool CanAccessAll, Guid UserId, List<Guid> SharedAgentIds);
}