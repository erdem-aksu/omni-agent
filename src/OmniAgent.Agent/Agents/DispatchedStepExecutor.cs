using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Nodes;
using OmniAgent.Workers;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Agents;

public class DispatchedStepExecutor : ITransientDependency
{
    private readonly IAutomationExecutionEngine _executionEngine;
    private readonly IAgentRunAppService _automationRunAppService;
    private readonly AgentRunCancellationRegistry _runCancellations;
    private readonly AgentStepRunRegistry _runRegistry;
    private readonly AgentStepCapacityGuard _capacity;
    private readonly AgentResourceGuard _resourceGuard;
    private readonly IClock _clock;

    internal TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(NodeConsts.OfflineThresholdSeconds / 3);

    public DispatchedStepExecutor(
        IAutomationExecutionEngine executionEngine,
        IAgentRunAppService automationRunAppService,
        AgentRunCancellationRegistry runCancellations,
        AgentStepRunRegistry runRegistry,
        AgentStepCapacityGuard capacity,
        AgentResourceGuard resourceGuard,
        IClock clock)
    {
        _executionEngine = executionEngine;
        _automationRunAppService = automationRunAppService;
        _runCancellations = runCancellations;
        _runRegistry = runRegistry;
        _capacity = capacity;
        _resourceGuard = resourceGuard;
        _clock = clock;
    }

    public Task<AgentStepDispatchResultDto> ExecuteAsync(
        AgentStepDispatchDto dispatch,
        Kernel kernel,
        AgentDto agent,
        CancellationToken cancellationToken) =>
        _runRegistry.ExecuteOnceAsync(
            dispatch.RunId,
            async () =>
            {
                if (agent.Status != AgentStatus.Running)
                {
                    return AgentStepDispatchResultDto.CreateError(dispatch.RunId, "Agent is stopped.");
                }

                if (!_resourceGuard.AreResourcesAvailable())
                {
                    return AgentStepDispatchResultDto.CreateBusy(dispatch.RunId, "The agent is under resource pressure; the step will be retried.");
                }

                // An exempt run, such as a chat reply, never waits for the automation capacity, so it is not counted against it.
                var usesCapacity = dispatch.CapacityPolicy == RunCapacityPolicy.Counted;

                if (usesCapacity && !_capacity.TryAcquire())
                {
                    return AgentStepDispatchResultDto.CreateBusy(dispatch.RunId, "The agent is busy; the step will be retried.");
                }

                try
                {
                    return await ExecuteCoreAsync(dispatch, kernel, agent, cancellationToken);
                }
                finally
                {
                    if (usesCapacity)
                    {
                        _capacity.Release();
                    }
                }
            }
        );

    private async Task<AgentStepDispatchResultDto> ExecuteCoreAsync(
        AgentStepDispatchDto dispatch,
        Kernel kernel,
        AgentDto agent,
        CancellationToken cancellationToken)
    {
        var context = CreateContext(dispatch, kernel, agent);
        context.RunTracker = new AgentRunTracker(
            new AgentRunBudget(dispatch.Automation.MaxTokens, dispatch.Automation.MaxToolCalls)
        );
        var runCancellation = _runCancellations.Register(dispatch.RunId, cancellationToken);

        try
        {
            if (runCancellation.IsCancellationRequested)
            {
                return AgentStepDispatchResultDto.CreateError(
                    dispatch.RunId,
                    "The run was cancelled.",
                    AgentRunStatus.Cancelled
                );
            }

            if (await ReportRunAsync(AgentRunReport.CreateStarted(context)) is { AlreadyStarted: true } started)
            {
                // The server keeps the result of a step that finished before the agent restarted.
                return started.ExistingStepResult ?? AgentStepDispatchResultDto.CreateError(
                    dispatch.RunId,
                    "The agent restarted while running this step. It was not run again because its actions may already have been performed."
                );
            }

            StepExecutionResult stepResult;

            using var heartbeatCancellation = CancellationTokenSource.CreateLinkedTokenSource(runCancellation);
            var heartbeatTask = HeartbeatRunAsync(context.RunId, heartbeatCancellation.Token);

            try
            {
                stepResult = await _executionEngine.ExecuteStepAsync(context, dispatch.Step, runCancellation);
            }
            catch (Exception ex)
            {
                stepResult = StepExecutionResult.CreateFailure(ex.Message);
                context.StepResults[dispatch.Step.Order] = stepResult;
            }
            finally
            {
                await heartbeatCancellation.CancelAsync();
                await heartbeatTask;
            }

            var executionResult = CreateExecutionResult(stepResult, runCancellation);
            await ReportRunAsync(AgentRunReport.CreateFinished(context, executionResult));

            return CreateResult(dispatch.RunId, stepResult, executionResult.Status);
        }
        finally
        {
            _runCancellations.Unregister(dispatch.RunId);
        }
    }

    private AutomationExecutionContext CreateContext(AgentStepDispatchDto dispatch, Kernel kernel, AgentDto agent)
    {
        var context = new AutomationExecutionContext
        {
            RunId = dispatch.RunId,
            ParentRunId = dispatch.ParentRunId,
            AutomationId = dispatch.AutomationId,
            Kernel = kernel,
            Agent = agent,
            Automation = dispatch.Automation,
            IsDryRun = dispatch.DryRun,
            ExecutionStartTime = _clock.Now
        };

        context.Automation.UserId ??= dispatch.OwnerUserId;
        context.Automation.Timeout = TimeSpan.FromSeconds(dispatch.TimeoutSeconds);
        context.CurrentStepIndex = dispatch.Step.Order;

        if (!string.IsNullOrEmpty(dispatch.TriggerEventName))
        {
            context.GlobalContext["EventName"] = dispatch.TriggerEventName;
        }

        var eventData = new Dictionary<string, string?>();

        if (dispatch.ParentRunId is { } parentRunId)
        {
            eventData[AgentRunTriggerKeys.ParentRunId] = parentRunId.ToString();
        }

        foreach (var entry in dispatch.TriggerEventData)
        {
            eventData[entry.Key] = entry.Value;
        }

        context.GlobalContext["EventData"] = eventData;

        foreach (var entry in dispatch.TriggerParameters)
        {
            context.UserContext[entry.Key] = entry.Value;
        }

        if (dispatch.LoopStepOrder is { } loopStepOrder)
        {
            context.LoopStack.Add(
                new AutomationLoopFrame
                {
                    LoopStepOrder = loopStepOrder,
                    EndOrder = dispatch.LoopEndOrder ?? loopStepOrder,
                    MaxIterations = dispatch.LoopMaxIterations ?? 1,
                    UntilCondition = dispatch.LoopUntilCondition,
                    Index = dispatch.LoopIterationIndex ?? 0
                }
            );
        }

        foreach (var iteration in dispatch.LoopIterations)
        {
            context.LoopIterations.Add(
                new AutomationLoopIteration
                {
                    LoopStepOrder = iteration.LoopStepOrder,
                    Index = iteration.Index,
                    StepResults = iteration.StepResults.ToDictionary(
                        x => x.Key,
                        x => new StepExecutionResult
                        {
                            Success = x.Value.Success,
                            Result = x.Value.Result,
                            ErrorMessage = x.Value.ErrorMessage,
                            Duration = x.Value.Duration
                        }
                    )
                }
            );
        }

        foreach (var previous in dispatch.PreviousStepResults)
        {
            context.StepResults[previous.Order] = new StepExecutionResult
            {
                Success = previous.Success,
                Result = previous.Result,
                ErrorMessage = previous.ErrorMessage,
                Duration = previous.Duration,
                RetryCount = previous.RetryCount,
                SideEffectCompleted = previous.SideEffectCompleted
            };
        }

        return context;
    }

    private static AutomationExecutionResult CreateExecutionResult(
        StepExecutionResult stepResult,
        CancellationToken cancellationToken)
    {
        var result = stepResult.Success || stepResult.Skipped
            ? AutomationExecutionResult.CreateSuccess([stepResult])
            : AutomationExecutionResult.CreateFailure([stepResult], stepResult.ErrorMessage);

        if (!stepResult.Success && cancellationToken.IsCancellationRequested)
        {
            result.Status = AgentRunStatus.Cancelled;
            result.ErrorMessage = "The run was cancelled.";
        }

        return result;
    }

    private static AgentStepDispatchResultDto CreateResult(Guid runId, StepExecutionResult stepResult, AgentRunStatus status) =>
        new()
        {
            RunId = runId,
            Success = stepResult.Success,
            Skipped = stepResult.Skipped,
            Status = status,
            Result = stepResult.Result,
            ErrorMessage = stepResult.ErrorMessage,
            Duration = stepResult.Duration,
            RetryCount = stepResult.RetryCount,
            SideEffectCompleted = stepResult.SideEffectCompleted,
            ToolsUsed = stepResult.ToolsUsed,
            LoopCompleted = stepResult.LoopCompleted
        };

    private async Task HeartbeatRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(HeartbeatInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    // The cancel message is lost while the agent is disconnected, and an older server returns no result.
                    if (await _automationRunAppService.HeartbeatRunForClientAsync(runId) is { Cancelled: true })
                    {
                        _runCancellations.Cancel(runId);
                    }
                }
                catch
                {
                    // ignore
                }
            }
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
    }

    private async Task<AgentRunReportResultDto?> ReportRunAsync(AgentRunDto run)
    {
        try
        {
            return await _automationRunAppService.ReportRunForClientAsync(run);
        }
        catch
        {
            return null;
        }
    }
}