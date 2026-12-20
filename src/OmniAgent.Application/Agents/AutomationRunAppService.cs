using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Settings;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Settings;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AutomationRunAppService : OmniAgentAppService, IAutomationRunAppService
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly ILocalEventBus _localEventBus;

    public AutomationRunAppService(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<Automation, Guid> automationRepository,
        IRepository<Agent, Guid> agentRepository,
        AgentAccessPolicy agentAccessPolicy,
        ILocalEventBus localEventBus)
    {
        _automationRunRepository = automationRunRepository;
        _automationRepository = automationRepository;
        _agentRepository = agentRepository;
        _agentAccessPolicy = agentAccessPolicy;
        _localEventBus = localEventBus;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<AutomationRunDto>> GetPagedListAsync(AutomationRunListRequestDto input)
    {
        var page = await (await GetAccessibleQueryAsync(forWrite: false))
            .WhereIf(input.AutomationId.HasValue, x => x.AutomationId == input.AutomationId)
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status)
            .ToPagedListAsync<AutomationRun, AutomationRun>(
                input,
                AsyncExecuter,
                query: q => q.OrderByDescending(x => x.StartTime).ThenByDescending(x => x.Id)
            );

        var items = page.Items.Select(ObjectMapper.Map<AutomationRun, AutomationRunDto>).ToList();
        var candidateRunIds = items.Where(x => x.Status.IsResumable()).Select(x => x.Id).ToList();

        if (candidateRunIds.Count > 0)
        {
            var runIdsWithCompletedStep = (await AsyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(x => candidateRunIds.Contains(x.Id) && x.Steps.Any(s => s.Status == AutomationStepStatus.Completed))
                .Select(x => x.Id)
            )).ToHashSet();

            foreach (var item in items.Where(x => runIdsWithCompletedStep.Contains(x.Id)))
            {
                item.CanResume = true;
            }
        }

        return new PagedListDto<AutomationRunDto>(items, page.TotalCount, page.PageSize, page.PageIndex);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AutomationRunDto> GetAsync(Guid id)
    {
        var run = await AsyncExecuter.FirstOrDefaultAsync(
                      (await GetAccessibleQueryAsync(forWrite: false))
                      .Where(x => x.Id == id)
                      .Include($"{nameof(AutomationRun.Steps)}.{nameof(AutomationStepRun.ToolCalls)}")
                  )
                  ?? throw new EntityNotFoundException(typeof(AutomationRun), id);

        var dto = ObjectMapper.Map<AutomationRun, AutomationRunDto>(run);
        dto.Steps = dto.Steps.OrderBy(x => x.Order).ToList();
        dto.CanResume = dto.Status.IsResumable() && dto.Steps.Any(x => x.Status == AutomationStepStatus.Completed);

        foreach (var step in dto.Steps)
        {
            step.ToolCalls = step.ToolCalls.OrderBy(x => x.StartTime).ToList();
        }

        return dto;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task CancelAsync(Guid id)
    {
        var run = await AsyncExecuter.FirstOrDefaultAsync(
                      (await GetAccessibleQueryAsync(forWrite: true)).Where(x => x.Id == id)
                  )
                  ?? throw new EntityNotFoundException(typeof(AutomationRun), id);

        if (run.Status == AutomationRunStatus.Running)
        {
            MarkCancelled(run);
            await _automationRunRepository.UpdateAsync(run, autoSave: true);
        }

        await _localEventBus.PublishAsync(new AutomationRunCancelEventData { AgentId = run.AgentId, RunId = run.Id }, false);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task CancelAllAsync(Guid agentId)
    {
        var agentExists = await AsyncExecuter.AnyAsync(
            (await GetAccessibleAgentQueryAsync(forWrite: true)).Where(x => x.Id == agentId)
        );

        if (!agentExists)
        {
            throw new EntityNotFoundException(typeof(Agent), agentId);
        }

        var runs = await AsyncExecuter.ToListAsync(
            (await _automationRunRepository.GetQueryableAsync())
            .Where(x => x.AgentId == agentId && x.Status == AutomationRunStatus.Running)
        );

        foreach (var run in runs)
        {
            MarkCancelled(run);
        }

        await _automationRunRepository.UpdateManyAsync(runs, autoSave: true);

        await _localEventBus.PublishAsync(new AutomationRunCancelEventData { AgentId = agentId }, false);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<AutomationRunReportResultDto> ReportRunForClientAsync(AutomationRunDto input)
    {
        var agentId = GetCallerAgentId();

        var automation = await _automationRepository.FindAsync(input.AutomationId);

        if (automation == null)
        {
            return new AutomationRunReportResultDto();
        }

        if (automation.AgentId != agentId)
        {
            await CheckCanReportDispatchedStepAsync(agentId, automation.AgentId);
        }

        var run = await AsyncExecuter.FirstOrDefaultAsync(
            (await _automationRunRepository.GetQueryableAsync())
            .Where(x => x.Id == input.Id)
            .Include(x => x.Steps)
        );

        if (run != null && run.AgentId != agentId)
        {
            throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);
        }

        var isNew = run == null;
        run ??= new AutomationRun(input.Id);

        Sanitize(input);
        ObjectMapper.Map(input, run);
        run.AgentId = agentId;
        run.AutomationName = automation.Name.Truncate(AutomationRunLimits.MaxNameLength)!;

        if (run.Status == AutomationRunStatus.Running)
        {
            run.LastHeartbeatAtUtc = Clock.Now;
        }

        if (isNew)
        {
            await _automationRunRepository.InsertAsync(run, autoSave: true);
        }
        else
        {
            await _automationRunRepository.UpdateAsync(run, autoSave: true);
        }

        return input.Status is AutomationRunStatus.Failed or AutomationRunStatus.TimedOut or AutomationRunStatus.BudgetExceeded
            ? await PauseOnConsecutiveFailuresAsync(automation)
            : new AutomationRunReportResultDto();
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task HeartbeatRunForClientAsync(Guid id)
    {
        var agentId = GetCallerAgentId();
        var now = Clock.Now;

        await (await _automationRunRepository.GetQueryableAsync())
            .Where(x => x.Id == id && x.AgentId == agentId && x.Status == AutomationRunStatus.Running)
            .ExecuteUpdateAsync(b => b.SetProperty(x => x.LastHeartbeatAtUtc, now));
    }

    // A dispatched step runs on the target agent's worker, so the target reports the run of the
    // automation that dispatched it. The target must be reachable from the automation's owner,
    // exactly like a delegation target.
    private async Task CheckCanReportDispatchedStepAsync(Guid callerAgentId, Guid automationAgentId)
    {
        var automationAgent = await _agentRepository.FindAsync(automationAgentId)
                              ?? throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);

        await LazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>()
            .ResolveTargetAsync(automationAgent.UserId, callerAgentId);
    }

    private async Task<AutomationRunReportResultDto> PauseOnConsecutiveFailuresAsync(Automation automation)
    {
        var threshold = automation.MaxConsecutiveFailures
                        ?? await SettingProvider.GetAsync<int>(OmniAgentSettings.Agent.Automation.MaxConsecutiveFailures);

        if (threshold <= 0)
        {
            return new AutomationRunReportResultDto();
        }

        var recent = await AsyncExecuter.ToListAsync(
            (await _automationRunRepository.GetQueryableAsync())
            .Where(
                x => x.AutomationId == automation.Id
                     && x.Status != AutomationRunStatus.Running
                     && x.Status != AutomationRunStatus.Cancelled
            )
            .OrderByDescending(x => x.StartTime)
            .Take(threshold)
            .Select(x => x.Status)
        );

        var failures = recent.TakeWhile(x => x != AutomationRunStatus.Completed).Count();

        if (failures < threshold)
        {
            return new AutomationRunReportResultDto { ConsecutiveFailures = failures };
        }

        if (automation.IsActive)
        {
            automation.IsActive = false;
            await _automationRepository.UpdateAsync(automation, autoSave: true);
        }

        return new AutomationRunReportResultDto { AutomationPaused = true, ConsecutiveFailures = failures };
    }

    private void MarkCancelled(AutomationRun run)
    {
        run.Status = AutomationRunStatus.Cancelled;
        run.EndTime = Clock.Now;
        run.Duration = run.EndTime - run.StartTime;
    }

    private static void Sanitize(AutomationRunDto run)
    {
        run.ErrorMessage = run.ErrorMessage.Truncate(AutomationRunLimits.MaxErrorLength);
        run.TriggerEventName = run.TriggerEventName.Truncate(AutomationRunLimits.MaxNameLength);
        run.TriggerEventData = SanitizeTrigger(run.TriggerEventData);
        run.TriggerParameters = SanitizeTrigger(run.TriggerParameters);
        run.Steps = run.Steps.Take(AutomationRunLimits.MaxSteps).ToList();

        var remainingToolCalls = AutomationRunLimits.MaxToolCallsPerRun;

        foreach (var step in run.Steps)
        {
            step.Name = step.Name.Truncate(AutomationRunLimits.MaxNameLength)!;
            step.ErrorMessage = step.ErrorMessage.Truncate(AutomationRunLimits.MaxErrorLength);
            step.OutputSummary = step.OutputSummary.Truncate(AutomationRunLimits.MaxOutputSummaryLength);
            step.ToolCalls = step.ToolCalls.Take(remainingToolCalls).ToList();
            remainingToolCalls -= step.ToolCalls.Count;

            foreach (var toolCall in step.ToolCalls)
            {
                toolCall.PluginName = toolCall.PluginName.Truncate(AutomationRunLimits.MaxNameLength)!;
                toolCall.FunctionName = toolCall.FunctionName.Truncate(AutomationRunLimits.MaxNameLength)!;
                toolCall.ErrorMessage = toolCall.ErrorMessage.Truncate(AutomationRunLimits.MaxErrorLength);
                toolCall.ArgumentsSummary = toolCall.ArgumentsSummary.Truncate(AutomationRunLimits.MaxArgumentsSummaryLength);
                toolCall.ResultSummary = toolCall.ResultSummary.Truncate(AutomationRunLimits.MaxResultSummaryLength);
            }
        }
    }

    private static Dictionary<string, string?> SanitizeTrigger(Dictionary<string, string?> values) =>
        values
            .Take(AutomationRunLimits.MaxTriggerEntries)
            .ToDictionary(
                x => x.Key.Truncate(AutomationRunLimits.MaxNameLength)!,
                x => x.Value.Truncate(AutomationRunLimits.MaxTriggerValueLength)
            );

    private async Task<IQueryable<AutomationRun>> GetAccessibleQueryAsync(bool forWrite)
    {
        var agentIds = (await GetAccessibleAgentQueryAsync(forWrite)).Select(x => x.Id);

        return (await _automationRunRepository.GetQueryableAsync()).Where(x => agentIds.Contains(x.AgentId));
    }

    private async Task<IQueryable<Agent>> GetAccessibleAgentQueryAsync(bool forWrite)
    {
        var canAccessAllUsers = await AuthorizationService.IsGrantedAsync(
            forWrite ? OmniAgentPermissions.Agents.Upsert : OmniAgentPermissions.Agents.Default
        );
        var userId = CurrentUser.GetId();
        var sharedAgentIds = forWrite
            ? await _agentAccessPolicy.GetSharedAgentIdsAsync(userId, AgentAccessLevel.Operate)
            : [];

        return (await _agentRepository.GetQueryableAsync())
            .Where(x => canAccessAllUsers || x.UserId == userId || sharedAgentIds.Contains(x.Id));
    }
}