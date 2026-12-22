using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Data;
using OmniAgent.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentTaskCompletionJob : IAgentTaskCompletionJob, ITransientDependency
{
    private const int BatchSize = 50;
    private const int StartGracePeriodMinutes = 30;

    private readonly IRepository<AgentTask, Guid> _agentTaskRepository;
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IDistributedEventBus _eventBus;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly IClock _clock;
    private readonly ILogger<AgentTaskCompletionJob> _logger;

    public AgentTaskCompletionJob(
        IRepository<AgentTask, Guid> agentTaskRepository,
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<Agent, Guid> agentRepository,
        IDistributedEventBus eventBus,
        IUnitOfWorkManager unitOfWorkManager,
        IStringLocalizer<OmniAgentResource> localizer,
        IClock clock,
        ILogger<AgentTaskCompletionJob> logger)
    {
        _agentTaskRepository = agentTaskRepository;
        _automationRunRepository = automationRunRepository;
        _agentRepository = agentRepository;
        _eventBus = eventBus;
        _unitOfWorkManager = unitOfWorkManager;
        _localizer = localizer;
        _clock = clock;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        var now = _clock.Now;
        List<AgentTask> tasks;
        ILookup<Guid?, AutomationRun> runsByTask;
        Dictionary<Guid, string> agentNames;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            tasks = await _agentTaskRepository.AsyncExecuter.ToListAsync(
                (await _agentTaskRepository.GetQueryableAsync())
                .Where(x => x.Status == AgentTaskStatus.Delivered || x.Status == AgentTaskStatus.Running)
                .OrderBy(x => x.CreationTime)
                .Take(BatchSize)
            );

            var taskIds = tasks.Select(x => (Guid?) x.Id).ToList();
            var chatAgentIds = tasks
                .Where(x => x.ChatSessionId.HasValue)
                .Select(x => x.ToAgentId)
                .Distinct()
                .ToList();

            runsByTask = (await _automationRunRepository.AsyncExecuter.ToListAsync(
                (await _automationRunRepository.WithDetailsAsync(x => x.Steps))
                .Where(x => taskIds.Contains(x.AgentTaskId))
            )).ToLookup(x => x.AgentTaskId);

            agentNames = (await _agentRepository.AsyncExecuter.ToListAsync(
                (await _agentRepository.GetQueryableAsync())
                .Where(x => chatAgentIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name })
            )).ToDictionary(x => x.Id, x => x.Name);

            await unitOfWork.CompleteAsync();
        }

        foreach (var task in tasks)
        {
            try
            {
                await CompleteIfFinishedAsync(task, runsByTask[task.Id].ToList(), agentNames, now);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Completing agent task {TaskId} failed", task.Id);
            }
        }
    }

    private async Task CompleteIfFinishedAsync(
        AgentTask task,
        List<AutomationRun> runs,
        Dictionary<Guid, string> agentNames,
        DateTime now)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        if (runs.Count == 0)
        {
            if ((task.DeliveredAt ?? task.CreationTime) > now.AddMinutes(-StartGracePeriodMinutes))
            {
                return;
            }

            if (await TryCompleteAsync(task, false, null, _localizer["AgentTaskNoAutomationRun"], now))
            {
                await unitOfWork.CompleteAsync();
            }

            return;
        }

        if (runs.Any(x => !x.IsTerminal()))
        {
            return;
        }

        var success = runs.All(x => x.Status == AutomationRunStatus.Completed);
        var result = AutomationRunResults.Join(runs);
        var error = success ? null : AutomationRunResults.FirstError(runs) ?? _localizer["AgentTaskRunDidNotComplete"];

        var toAgentName = task.ChatSessionId.HasValue
            ? agentNames.GetValueOrDefault(task.ToAgentId, string.Empty)
            : null;

        if (!await TryCompleteAsync(task, success, result, error, now))
        {
            return;
        }

        await unitOfWork.CompleteAsync();

        if (task.ChatSessionId is not { } chatSessionId)
        {
            return;
        }

        await _eventBus.PublishAsync(
            new AgentChatCommandEto
            {
                Type = AgentChatCommandType.SendSessionMessage,
                AgentId = task.FromAgentId,
                SessionId = chatSessionId,
                Message = success
                    ? $"[Agent task completed]\nTask: {task.TaskText}\nResult from {toAgentName}:\n{result}\nBriefly report the result to the user."
                    : $"[Agent task failed]\nTask: {task.TaskText}\nError from {toAgentName}: {error}\nInform the user about the failure."
            }
        );
    }

    private async Task<bool> TryCompleteAsync(
        AgentTask task,
        bool success,
        string? result,
        string? error,
        DateTime now)
    {
        var updated = await (await _agentTaskRepository.GetQueryableAsync())
            .Where(x => x.Id == task.Id && (x.Status == AgentTaskStatus.Delivered || x.Status == AgentTaskStatus.Running))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, success ? AgentTaskStatus.Completed : AgentTaskStatus.Failed)
                    .SetProperty(x => x.Result, result)
                    .SetProperty(x => x.ErrorMessage, error)
                    .SetProperty(x => x.CompletedAt, now)
                    .SetProperty(x => x.LastModificationTime, now)
            );

        return updated > 0;
    }
}