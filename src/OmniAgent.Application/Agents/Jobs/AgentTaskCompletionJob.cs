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
        List<Guid> taskIds;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            taskIds = await _agentTaskRepository.AsyncExecuter.ToListAsync(
                (await _agentTaskRepository.GetQueryableAsync())
                .Where(x => x.Status == AgentTaskStatus.Delivered || x.Status == AgentTaskStatus.Running)
                .OrderBy(x => x.CreationTime)
                .Take(BatchSize)
                .Select(x => x.Id)
            );

            await unitOfWork.CompleteAsync();
        }

        foreach (var taskId in taskIds)
        {
            try
            {
                await CompleteIfFinishedAsync(taskId, now);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Completing agent task {TaskId} failed", taskId);
            }
        }
    }

    private async Task CompleteIfFinishedAsync(Guid taskId, DateTime now)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var task = await _agentTaskRepository.FindAsync(taskId);

        if (task is null || task.Status is not (AgentTaskStatus.Delivered or AgentTaskStatus.Running))
        {
            return;
        }

        var runs = await _automationRunRepository.AsyncExecuter.ToListAsync(
            (await _automationRunRepository.WithDetailsAsync(x => x.Steps))
            .Where(x => x.AgentTaskId == taskId)
        );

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
            ? (await _agentRepository.FindAsync(task.ToAgentId))?.Name ?? string.Empty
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