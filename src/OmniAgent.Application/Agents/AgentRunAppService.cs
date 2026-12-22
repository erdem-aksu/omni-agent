using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Volo.Abp.Auditing;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentRunAppService : OmniAgentAppService, IAgentRunAppService
{
    private static readonly TimeSpan StartTimeTolerance = TimeSpan.FromMilliseconds(100);

    private readonly IRepository<AgentRun, Guid> _automationRunRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IRepository<AutomationStepRun, Guid> _automationStepRunRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IDistributedEventBus _distributedEventBus;

    public AgentRunAppService(
        IRepository<AgentRun, Guid> automationRunRepository,
        IRepository<Automation, Guid> automationRepository,
        IRepository<AutomationStepRun, Guid> automationStepRunRepository,
        IRepository<Agent, Guid> agentRepository,
        AgentAccessPolicy agentAccessPolicy,
        IDistributedEventBus distributedEventBus)
    {
        _automationRunRepository = automationRunRepository;
        _automationRepository = automationRepository;
        _automationStepRunRepository = automationStepRunRepository;
        _agentRepository = agentRepository;
        _agentAccessPolicy = agentAccessPolicy;
        _distributedEventBus = distributedEventBus;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<AgentRunDto>> GetPagedListAsync(AgentRunListRequestDto input)
    {
        var page = await (await GetAccessibleQueryAsync(forWrite: false))
            .WhereIf(input.AutomationId.HasValue, x => x.AutomationId == input.AutomationId)
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status)
            .ToPagedListAsync<AgentRun, AgentRun>(
                input,
                AsyncExecuter,
                query: q => q.OrderByDescending(x => x.StartTime).ThenByDescending(x => x.Id)
            );

        var items = page.Items.Select(ObjectMapper.Map<AgentRun, AgentRunDto>).ToList();
        var candidateRunIds = items.Where(x => x.Status.IsResumable()).Select(x => x.Id).ToList();

        if (candidateRunIds.Count > 0)
        {
            var runIdsWithCompletedStep = (await AsyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(x => candidateRunIds.Contains(x.Id) && x.Steps.Any(s => s.Status == AgentStepStatus.Completed))
                .Select(x => x.Id)
            )).ToHashSet();

            foreach (var item in items.Where(x => runIdsWithCompletedStep.Contains(x.Id)))
            {
                item.CanResume = true;
            }
        }

        return new PagedListDto<AgentRunDto>(items, page.TotalCount, page.PageSize, page.PageIndex);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentRunDto> GetAsync(Guid id)
    {
        var run = await AsyncExecuter.FirstOrDefaultAsync(
                      (await GetAccessibleQueryAsync(forWrite: false))
                      .Where(x => x.Id == id)
                      .Include($"{nameof(AgentRun.Steps)}.{nameof(AgentStepRun.ToolCalls)}")
                  )
                  ?? throw new EntityNotFoundException(typeof(AgentRun), id);

        var dto = ObjectMapper.Map<AgentRun, AgentRunDto>(run);
        dto.Steps = dto.Steps.OrderBy(x => x.Order).ToList();
        dto.CanResume = dto.Status.IsResumable() && dto.Steps.Any(x => x.Status == AgentStepStatus.Completed);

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
                  ?? throw new EntityNotFoundException(typeof(AgentRun), id);

        if (run.Status == AgentRunStatus.Running)
        {
            MarkCancelled(run);
            await _automationRunRepository.UpdateAsync(run, autoSave: true);
        }

        await _distributedEventBus.PublishAsync(new AgentRunCancelEventData { AgentId = run.AgentId, RunId = run.Id }, false);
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
            .Where(x => x.AgentId == agentId && x.Status == AgentRunStatus.Running)
        );

        foreach (var run in runs)
        {
            MarkCancelled(run);
        }

        await _automationRunRepository.UpdateManyAsync(runs, autoSave: true);

        await _distributedEventBus.PublishAsync(new AgentRunCancelEventData { AgentId = agentId }, false);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<AgentRunReportResultDto> ReportRunForClientAsync(AgentRunDto input)
    {
        var agentId = GetCallerAgentId();

        Automation? automation = null;

        var run = await AsyncExecuter.FirstOrDefaultAsync(
            (await _automationRunRepository.GetQueryableAsync())
            .Where(x => x.Id == input.Id)
            .Include(x => x.Steps)
        );

        if (input.AutomationId is { } automationId)
        {
            automation = await _automationRepository.FindAsync(automationId);

            if (automation == null)
            {
                return new AgentRunReportResultDto();
            }

            if (automation.Steps.All(x => x.TargetAgentId != agentId))
            {
                await CheckCanReportDispatchedStepAsync(agentId, automation);
            }
        }
        else if (run?.AgentId != agentId)
        {
            // A chat run has no automation to authorize through, so a new run must belong to a step
            // that was dispatched to the reporting agent. An existing run stays its agent's even
            // after the step moved on to a new run.
            var stepRun = await AsyncExecuter.FirstOrDefaultAsync(
                (await _automationStepRunRepository.GetQueryableAsync())
                .Where(x => x.AgentRunId == input.Id)
            );

            if (stepRun?.TargetAgentId != agentId)
            {
                throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);
            }
        }

        if (run != null && run.AgentId != agentId)
        {
            throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);
        }

        // A retried request repeats the same start time; a later one means the agent restarted and got the step again.
        if (run != null && input.Status == AgentRunStatus.Running && input.StartTime - run.StartTime > StartTimeTolerance)
        {
            // A step that already finished is never run twice; its stored result is handed back instead.
            if (run.Steps.FirstOrDefault(
                    x => x.Status is AgentStepStatus.Completed or AgentStepStatus.Skipped or AgentStepStatus.Failed
                ) is { } finishedStep)
            {
                return new AgentRunReportResultDto
                {
                    AlreadyStarted = true,
                    ExistingStepResult = new AgentStepDispatchResultDto
                    {
                        RunId = run.Id,
                        Success = finishedStep.Status == AgentStepStatus.Completed,
                        Skipped = finishedStep.Status == AgentStepStatus.Skipped,
                        Status = run.Status != AgentRunStatus.Running
                            ? run.Status
                            : finishedStep.Status == AgentStepStatus.Failed ? AgentRunStatus.Failed : AgentRunStatus.Completed,
                        Result = finishedStep.OutputSummary,
                        ErrorMessage = finishedStep.ErrorMessage,
                        Duration = finishedStep.Duration ?? TimeSpan.Zero,
                        RetryCount = finishedStep.RetryCount,
                        SideEffectCompleted = finishedStep.SideEffectCompleted
                    }
                };
            }

            // A run with no finished step was cut off, so the restarted agent may run the half-done step again.
            if (run.Status == AgentRunStatus.Running)
            {
                run.StartTime = input.StartTime;
                run.LastHeartbeatAtUtc = Clock.Now;
                await _automationRunRepository.UpdateAsync(run, autoSave: true);

                return new AgentRunReportResultDto();
            }

            return new AgentRunReportResultDto { AlreadyStarted = true };
        }

        var isNew = run == null;
        run ??= new AgentRun(input.Id);

        Sanitize(input);
        ObjectMapper.Map(input, run);
        run.AgentId = agentId;

        if (automation != null)
        {
            run.AutomationName = automation.Name.Truncate(AgentRunLimits.MaxNameLength)!;
        }

        if (run.Status == AgentRunStatus.Running)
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

        return new AgentRunReportResultDto();
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<AgentRunHeartbeatResultDto> HeartbeatRunForClientAsync(Guid id)
    {
        var agentId = GetCallerAgentId();
        var now = Clock.Now;

        await (await _automationRunRepository.GetQueryableAsync())
            .Where(x => x.Id == id && x.AgentId == agentId && x.Status == AgentRunStatus.Running)
            .ExecuteUpdateAsync(b => b.SetProperty(x => x.LastHeartbeatAtUtc, now));

        // Cancelling an automation run only marks its steps, while cancelling an agent run marks the run itself.
        var cancelled = await AsyncExecuter.AnyAsync(
                            (await _automationStepRunRepository.GetQueryableAsync())
                            .Where(x => x.AgentRunId == id && x.TargetAgentId == agentId && x.Status == AutomationStepStatus.Cancelled)
                            .NotCacheable()
                        )
                        || await AsyncExecuter.AnyAsync(
                            (await _automationRunRepository.GetQueryableAsync())
                            .Where(x => x.Id == id && x.AgentId == agentId && x.Status == AgentRunStatus.Cancelled)
                            .NotCacheable()
                        );

        return new AgentRunHeartbeatResultDto { Cancelled = cancelled };
    }

    // A dispatched step runs on the target agent's worker, so the target reports the run of the
    // automation that dispatched it. The target must be reachable from the automation's owner,
    // exactly like a delegation target.
    private async Task CheckCanReportDispatchedStepAsync(Guid callerAgentId, Automation automation)
    {
        await LazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>()
            .ResolveTargetAsync(automation.UserId, callerAgentId);
    }

    private void MarkCancelled(AgentRun run)
    {
        run.Status = AgentRunStatus.Cancelled;
        run.EndTime = Clock.Now;
        run.Duration = run.EndTime - run.StartTime;
    }

    private static void Sanitize(AgentRunDto run)
    {
        run.ErrorMessage = run.ErrorMessage.Truncate(AgentRunLimits.MaxErrorLength);
        run.TriggerEventName = run.TriggerEventName.Truncate(AgentRunLimits.MaxNameLength);
        run.TriggerEventData = SanitizeTrigger(run.TriggerEventData);
        run.TriggerParameters = SanitizeTrigger(run.TriggerParameters);
        run.Steps = run.Steps.Take(AgentRunLimits.MaxSteps).ToList();

        var remainingToolCalls = AgentRunLimits.MaxToolCallsPerRun;

        foreach (var step in run.Steps)
        {
            step.Name = step.Name.Truncate(AgentRunLimits.MaxNameLength)!;
            step.ErrorMessage = step.ErrorMessage.Truncate(AgentRunLimits.MaxErrorLength);
            step.OutputSummary = step.OutputSummary.Truncate(AgentRunLimits.MaxOutputSummaryLength);
            step.ToolCalls = step.ToolCalls.Take(remainingToolCalls).ToList();
            remainingToolCalls -= step.ToolCalls.Count;

            foreach (var toolCall in step.ToolCalls)
            {
                toolCall.PluginName = toolCall.PluginName.Truncate(AgentRunLimits.MaxNameLength)!;
                toolCall.FunctionName = toolCall.FunctionName.Truncate(AgentRunLimits.MaxNameLength)!;
                toolCall.ErrorMessage = toolCall.ErrorMessage.Truncate(AgentRunLimits.MaxErrorLength);
                toolCall.ArgumentsSummary = toolCall.ArgumentsSummary.Truncate(AgentRunLimits.MaxArgumentsSummaryLength);
                toolCall.ResultSummary = toolCall.ResultSummary.Truncate(AgentRunLimits.MaxResultSummaryLength);
            }
        }
    }

    private static Dictionary<string, string?> SanitizeTrigger(Dictionary<string, string?> values) =>
        values
            .Take(AgentRunLimits.MaxTriggerEntries)
            .ToDictionary(
                x => x.Key.Truncate(AgentRunLimits.MaxNameLength)!,
                x => x.Value.Truncate(AgentRunLimits.MaxTriggerValueLength)
            );

    private async Task<IQueryable<AgentRun>> GetAccessibleQueryAsync(bool forWrite)
    {
        var agentIds = (await GetAccessibleAgentQueryAsync(forWrite)).Select(x => x.Id);

        return (await _automationRunRepository.GetQueryableAsync()).Where(x => agentIds.Contains(x.AgentId));
    }

    private async Task<IQueryable<Agent>> GetAccessibleAgentQueryAsync(bool forWrite)
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(
            userId,
            forWrite ? ResourceCapability.Run : ResourceCapability.ReadData
        );

        return (await _agentRepository.GetQueryableAsync())
            .Where(x => access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id));
    }
}