using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

/// <summary>
/// Creates the server-side run and its step records for every automation trigger, so the
/// dispatch loop is the only place where automation steps are executed.
/// </summary>
public class AutomationRunStarter : IAutomationRunStarter, ITransientDependency
{
    private const string ChatEventName = "ChatMessageReceived";

    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<AutomationRunStarter> _logger;

    public AutomationRunStarter(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<Agent, Guid> agentRepository,
        IAutomationTargetAccessChecker targetAccessChecker,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<AutomationRunStarter> logger)
    {
        _automationRunRepository = automationRunRepository;
        _agentRepository = agentRepository;
        _targetAccessChecker = targetAccessChecker;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AutomationRun?> StartAsync(AutomationRunStartInput input) =>
        (await TryStartAsync(input)).Run;

    public async Task<AutomationRunStartResult> TryStartAsync(AutomationRunStartInput input)
    {
        Guid? automationId = input.Automation.IsBuiltIn ? null : input.Automation.Id;

        if (!input.CommitImmediately)
        {
            return await StartCoreAsync(input, automationId);
        }

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);
        var result = await StartCoreAsync(input, automationId);
        await unitOfWork.CompleteAsync();

        return result;
    }

    public async Task<AutomationRun?> StartChatAsync(ChatRunStartInput input)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var agent = await _agentRepository.FindAsync(input.AgentId);

        if (agent == null)
        {
            _logger.LogWarning("Chat run was not started because agent {AgentId} no longer exists", input.AgentId);

            return null;
        }

        var result = await StartCoreAsync(
            new AutomationRunStartInput
            {
                Automation = CreateChatAutomation(input, agent),
                TriggerType = AutomationType.EventTriggered,
                TriggerEventName = ChatEventName,
                TriggerEventData = input.EventData,
                PreserveTriggerEventData = true,
                ChatSessionId = input.ChatSessionId,
                CapacityPolicy = RunCapacityPolicy.Exempt,
                OrderingKey = input.ChatSessionId.ToString()
            },
            automationId: null
        );

        await unitOfWork.CompleteAsync();

        return result.Run;
    }

    private async Task<AutomationRunStartResult> StartCoreAsync(AutomationRunStartInput input, Guid? automationId)
    {
        var automation = input.Automation;
        var now = _clock.Now;
        var steps = automation.Steps.OrderBy(x => x.Order).Take(AgentRunLimits.MaxSteps).ToList();

        if (steps.Count == 0)
        {
            _logger.LogWarning("Automation {AutomationId} was not queued because it has no steps", automation.Id);

            return AutomationRunStartResult.Failed(AutomationRunStartFailureReason.NoSteps);
        }

        var targets = ResolveStepTargets(steps);

        if (targets.Any(x => x.Value == null))
        {
            _logger.LogWarning(
                "Automation {AutomationId} was not queued because it has no target agent for every step",
                automation.Id
            );

            return AutomationRunStartResult.Failed(AutomationRunStartFailureReason.MissingTargetAgent);
        }

        var targetIds = targets.Values.OfType<Guid>().Distinct().ToList();
        var agents = targetIds.Count == 0
            ? new Dictionary<Guid, Agent>()
            : (await _agentRepository.GetListAsync(x => targetIds.Contains(x.Id))).ToDictionary(x => x.Id);

        if (targetIds.Any(x => !agents.ContainsKey(x)))
        {
            _logger.LogWarning("Automation {AutomationId} targets an agent that no longer exists", automation.Id);

            return AutomationRunStartResult.Failed(AutomationRunStartFailureReason.TargetAgentNotFound);
        }

        try
        {
            await _targetAccessChecker.CheckAsync(automation.UserId, targetIds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Automation {AutomationId} was not queued because its owner cannot run a target agent",
                automation.Id
            );

            return AutomationRunStartResult.Failed(AutomationRunStartFailureReason.OwnerCannotAccessTargetAgent);
        }

        var run = CreateRun(input, automation, steps, targets, agents, now, automationId);

        await _automationRunRepository.InsertAsync(run, autoSave: true);

        return AutomationRunStartResult.Started(run);
    }

    private static Automation CreateChatAutomation(ChatRunStartInput input, Agent agent) =>
        new(Guid.NewGuid())
        {
            UserId = input.OwnerUserId,
            Name = "Chat",
            Type = AutomationType.EventTriggered,
            StepMode = StepExecutionMode.Sequential,
            Steps =
            [
                new AutomationStep
                {
                    Order = 1,
                    TargetAgentId = agent.Id,
                    Name = "Chat",
                    Description = "Reply to the user's chat message in plain text. The incoming message text is available in the event data as MessageText.",
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            ]
        };

    private AutomationRun CreateRun(
        AutomationRunStartInput input,
        Automation automation,
        List<AutomationStep> steps,
        Dictionary<int, Guid?> targets,
        Dictionary<Guid, Agent> agents,
        DateTime now,
        Guid? automationId)
    {
        var timeoutSeconds = automation.Timeout.HasValue
            ? Math.Clamp((int) automation.Timeout.Value.TotalSeconds, 1, AgentRunLimits.MaxStepTimeoutSeconds)
            : AutomationRunLimits.DefaultTimeoutSeconds;

        var resumedSteps = input.ResumedSteps
            .GroupBy(x => x.Order)
            .ToDictionary(x => x.Key, x => x.Last());

        var run = new AutomationRun(input.RunId ?? Guid.NewGuid())
        {
            AutomationId = automationId,
            ChatSessionId = input.ChatSessionId,
            CapacityPolicy = input.CapacityPolicy,
            OrderingKey = input.OrderingKey,
            OwnerUserId = automation.UserId,
            ParentRunId = input.ParentRunId,
            AgentTaskId = input.AgentTaskId,
            AutomationName = automation.Name.Truncate(AgentRunLimits.MaxNameLength)!,
            TriggerType = input.TriggerType,
            TriggerEventName = input.TriggerEventName.Truncate(AgentRunLimits.MaxNameLength),
            TriggerEventData = SanitizeTrigger(input.TriggerEventData, input.PreserveTriggerEventData),
            TriggerParameters = SanitizeTrigger(input.TriggerParameters),
            StartTime = now,
            DeadlineUtc = now.AddSeconds(timeoutSeconds),
            MaxTokens = automation.MaxTokens,
            MaxToolCalls = automation.MaxToolCalls,
            MaxModelRequestsPerStep = automation.MaxModelRequestsPerStep,
            IsDryRun = automation.DryRun
        };

        var hasPendingStep = false;

        foreach (var step in steps)
        {
            var targetAgentId = targets[step.Order]!.Value;

            var stepRun = new AutomationStepRun(Guid.NewGuid())
            {
                AutomationRunId = run.Id,
                Order = step.Order,
                Name = step.Name,
                TargetAgentId = targetAgentId,
                TargetAgentName = agents[targetAgentId].Name,
                AgentRunId = Guid.NewGuid(),
                Step = step,
                TimeoutSeconds = step.TimeoutSeconds
            };

            if (resumedSteps.TryGetValue(step.Order, out var resumed))
            {
                stepRun.Status = resumed.Success ? AutomationStepStatus.Completed : AutomationStepStatus.Failed;
                stepRun.Result = resumed.Result;
                stepRun.ErrorMessage = resumed.ErrorMessage;
                stepRun.Duration = resumed.Duration;
                stepRun.AttemptCount = resumed.RetryCount;
                stepRun.StartTime = now;
                stepRun.EndTime = now;
            }
            else
            {
                stepRun.Status = AutomationStepStatus.Pending;
                stepRun.NextAttemptTime = automation.StepMode == StepExecutionMode.Parallel
                    ? step.Dependencies.Count == 0 ? now : DateTime.MaxValue
                    : hasPendingStep ? DateTime.MaxValue : now;
                hasPendingStep = true;
            }

            run.Steps.Add(stepRun);
        }

        if (hasPendingStep)
        {
            run.Status = AutomationRunStatus.Pending;
        }
        else if (run.Steps.FirstOrDefault(x => x.Status == AutomationStepStatus.Failed) is { } failed)
        {
            run.Status = AutomationRunStatus.Failed;
            run.ErrorMessage = failed.ErrorMessage.Truncate(AutomationRunLimits.MaxErrorLength);
            run.EndTime = now;
            run.Duration = TimeSpan.Zero;
        }
        else
        {
            run.Status = AutomationRunStatus.Completed;
            run.EndTime = now;
            run.Duration = TimeSpan.Zero;
        }

        return run;
    }

    // Control steps carry no target of their own, so they run on the nearest agent step of the run.
    private static Dictionary<int, Guid?> ResolveStepTargets(List<AutomationStep> steps)
    {
        var targets = new Dictionary<int, Guid?>();
        Guid? previous = null;

        foreach (var step in steps)
        {
            if (step.TargetAgentId.HasValue)
            {
                previous = step.TargetAgentId;
            }

            targets[step.Order] = previous;
        }

        Guid? next = null;

        foreach (var step in steps.AsEnumerable().Reverse())
        {
            if (targets[step.Order] == null)
            {
                targets[step.Order] = next;
            }

            next = targets[step.Order] ?? next;
        }

        return targets;
    }

    private static Dictionary<string, string?> SanitizeTrigger(
        Dictionary<string, string?> values,
        bool preserveValues = false)
    {
        var result = new Dictionary<string, string?>();

        foreach (var (key, value) in values.Take(AgentRunLimits.MaxTriggerEntries))
        {
            result[key.Truncate(AgentRunLimits.MaxNameLength)!] = preserveValues
                ? value
                : value.Truncate(AgentRunLimits.MaxTriggerValueLength);
        }

        return result;
    }
}