using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HandlebarsDotNet;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Telemetry;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationExecutionEngine : IAutomationExecutionEngine, ITransientDependency
{
    private readonly AutomationStepConditionEvaluator _conditionEvaluator;
    private readonly AutomationStepExecutor _stepExecutor;
    private readonly AutomationEscalationService _escalationService;
    private readonly AutomationHumanInputService _humanInputService;
    private readonly AutomationDelegateService _delegateService;
    private readonly AutomationStepPromptBuilder _promptBuilder;

    public AutomationExecutionEngine(
        AutomationStepConditionEvaluator conditionEvaluator,
        AutomationStepExecutor stepExecutor,
        AutomationEscalationService escalationService,
        AutomationHumanInputService humanInputService,
        AutomationDelegateService delegateService,
        AutomationStepPromptBuilder promptBuilder)
    {
        _conditionEvaluator = conditionEvaluator;
        _stepExecutor = stepExecutor;
        _escalationService = escalationService;
        _humanInputService = humanInputService;
        _delegateService = delegateService;
        _promptBuilder = promptBuilder;
    }

    private async Task<StepExecutionResult?> TryBlockStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        StepExecutionResult blockedResult;

        if (!CheckStepDependencies(step, context, out var unsatisfiedStep))
        {
            blockedResult = StepExecutionResult.CreateSkipped($"Not all dependencies are satisfied. Unsatisfied step: {unsatisfiedStep}");
        }
        else
        {
            try
            {
                if (await CheckStepConditionWithRetryAsync(step, context, cancellationToken))
                {
                    return null;
                }

                blockedResult = StepExecutionResult.CreateSkipped("Condition not met");
            }
            catch (AutomationConditionException ex)
            {
                blockedResult = StepExecutionResult.CreateFailure(ex.Message);
            }
        }

        context.StepResults[step.Order] = blockedResult;

        if (blockedResult.Skipped)
        {
            step.Status = AgentStepStatus.Skipped;
        }
        else
        {
            step.Status = AgentStepStatus.Failed;
            step.ErrorMessage = blockedResult.ErrorMessage;
        }

        return blockedResult;
    }

    private async Task<bool> CheckStepConditionWithRetryAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        var maxRetries = Math.Max(context.Automation.MaxRetries, 0);

        for (var retryCount = 0; ; retryCount++)
        {
            try
            {
                return await _conditionEvaluator.CheckStepConditionAsync(step, context, cancellationToken);
            }
            catch (AutomationConditionException) when (step.IsConditionAIAssisted
                                                       && retryCount < maxRetries
                                                       && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount + 1)), cancellationToken);
            }
        }
    }

    public async Task<StepExecutionResult> ExecuteStepAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        CancellationToken cancellationToken = default)
    {
        if (step.LoopEndOrder.HasValue)
        {
            if (await TryBlockStepAsync(step, context, cancellationToken) is { } blockedLoopStart)
            {
                return blockedLoopStart;
            }

            var loopStartResult = StepExecutionResult.CreateSuccess("The loop started.");
            context.StepResults[step.Order] = loopStartResult;

            return loopStartResult;
        }

        if (context.LoopStack.Count > 0 && step.Order == context.LoopStack[^1].EndOrder)
        {
            if (await TryBlockStepAsync(step, context, cancellationToken) is { } blockedLoopEnd)
            {
                return blockedLoopEnd;
            }

            var loopEndResult = await ExecuteStepWithRetryAsync(step, context, cancellationToken);

            if (loopEndResult.Success)
            {
                try
                {
                    loopEndResult.LoopCompleted = IsLoopUntilConditionMet(context.LoopStack[^1], context);
                }
                catch (AutomationConditionException ex)
                {
                    loopEndResult.LoopCompleted = null;
                    loopEndResult.Success = false;
                    loopEndResult.ErrorMessage = ex.Message;
                }
            }

            return loopEndResult;
        }

        if (await TryBlockStepAsync(step, context, cancellationToken) is { } blocked)
        {
            return blocked;
        }

        return await ExecuteStepWithRetryAsync(step, context, cancellationToken);
    }

    // The server owns the iteration count; the worker only answers whether the until condition is met.
    private bool IsLoopUntilConditionMet(AutomationLoopFrame frame, AutomationExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(frame.UntilCondition))
        {
            return false;
        }

        var condition = _promptBuilder.RenderText(frame.UntilCondition, context);

        return _conditionEvaluator.EvaluateCondition(condition, context);
    }

    private async Task<StepExecutionResult> ExecuteStepAttemptAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        string? continuationPrompt,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        using var runScope = AgentRunContext.Begin(context.Automation.Id, context.RunTracker, stepOrder: step.Order, ownerUserId: context.Automation.UserId);
        using var activity = AutomationTelemetry.Source.StartActivity("automation.step");
        activity?.SetTag("automation.step.order", step.Order);
        activity?.SetTag("automation.step.name", step.Name);
        activity?.SetTag("automation.step.type", step.ExecutionType.ToString());

        var stepTimeout = ResolveStepTimeout(step, context);
        using var stepTimeoutSource = stepTimeout is { } timeout ? new CancellationTokenSource(timeout) : null;
        using var stepSource = stepTimeoutSource == null
            ? null
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stepTimeoutSource.Token);
        var stepToken = stepSource?.Token ?? cancellationToken;

        try
        {
            step.Status = AgentStepStatus.InProgress;
            step.StartTime = DateTime.UtcNow;

            var result = await ExecuteStepIterationsAsync(context, step, continuationPrompt, stepToken);

            if (stepTimeout is { } timeoutLimit && IsStepTimeout(stepTimeoutSource, cancellationToken))
            {
                result.Success = false;
                result.Skipped = false;
                result.ErrorMessage = CreateStepTimeoutMessage(step, timeoutLimit);
            }

            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.SideEffectCompleted = runScope.SideEffectOccurred;
            result.SideEffectsReplayable = runScope.SideEffectsReplayable;

            step.Status = result.Success ? AgentStepStatus.Completed : AgentStepStatus.Failed;
            step.EndTime = DateTime.UtcNow;
            step.Result = result.Result;
            step.ErrorMessage = result.ErrorMessage;

            context.StepResults[step.Order] = result;

            if (!result.Success)
            {
                activity?.SetStatus(ActivityStatusCode.Error, result.ErrorMessage);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            var message = context.TimedOut
                ? CreateTimeoutMessage(context)
                : stepTimeout is { } timeoutLimit && IsStepTimeout(stepTimeoutSource, cancellationToken)
                    ? CreateStepTimeoutMessage(step, timeoutLimit)
                    : ex.Message;

            activity?.SetStatus(ActivityStatusCode.Error, message);

            step.Status = AgentStepStatus.Failed;
            step.EndTime = DateTime.UtcNow;
            step.ErrorMessage = message;

            var failureResult = StepExecutionResult.CreateFailure(message, stopwatch.Elapsed);
            failureResult.SideEffectCompleted = runScope.SideEffectOccurred;
            failureResult.SideEffectsReplayable = runScope.SideEffectsReplayable;
            context.StepResults[step.Order] = failureResult;

            return failureResult;
        }
    }

    private async Task<StepExecutionResult> ExecuteStepIterationsAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        string? continuationPrompt,
        CancellationToken cancellationToken)
    {
        var items = _promptBuilder.ResolveForEachItems(step, context);

        if (items == null)
        {
            return await ExecuteStepBodyAsync(context, step, null, continuationPrompt, cancellationToken);
        }

        if (items.Count > AgentRunLimits.MaxStepIterations)
        {
            return StepExecutionResult.CreateFailure(
                $"The for-each step resolved to {items.Count} items, more than the limit of {AgentRunLimits.MaxStepIterations}."
            );
        }

        if (step.MaxConcurrency is { } concurrency && concurrency > 1 && items.Count > 1)
        {
            return await ExecuteForEachItemsConcurrentlyAsync(
                context,
                step,
                items,
                continuationPrompt,
                Math.Clamp(concurrency, 1, AgentRunLimits.MaxStepConcurrency),
                cancellationToken
            );
        }

        var results = new List<StepExecutionResult>(items.Count);

        foreach (var iteration in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await ExecuteStepBodyAsync(context, step, iteration, continuationPrompt, cancellationToken);
            results.Add(result);

            if (!result.Success && !result.Skipped)
            {
                break;
            }
        }

        return AggregateForEachResults(items.Count, results);
    }

    private async Task<StepExecutionResult> ExecuteForEachItemsConcurrentlyAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        IReadOnlyList<AutomationStepIteration> items,
        string? continuationPrompt,
        int maxConcurrency,
        CancellationToken cancellationToken)
    {
        var results = new StepExecutionResult?[items.Count];
        var tasks = new List<Task>(items.Count);
        var failed = 0;
        var cancelled = false;
        using var semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);

        foreach (var iteration in items)
        {
            try
            {
                await semaphore.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
                break;
            }

            if (Volatile.Read(ref failed) > 0)
            {
                semaphore.Release();
                break;
            }

            tasks.Add(RunItemAsync(iteration));
        }

        await Task.WhenAll(tasks);

        if (cancelled)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        var collected = new List<StepExecutionResult>(items.Count);
        foreach (var result in results)
        {
            collected.Add(result ?? StepExecutionResult.CreateSkipped("Not run because another item failed."));
        }

        return AggregateForEachResults(items.Count, collected);

        async Task RunItemAsync(AutomationStepIteration iteration)
        {
            try
            {
                var result = await ExecuteStepBodyAsync(context, step, iteration, continuationPrompt, cancellationToken);
                results[iteration.Index] = result;

                if (!result.Success && !result.Skipped)
                {
                    Interlocked.Increment(ref failed);
                }
            }
            finally
            {
                semaphore.Release();
            }
        }
    }

    private async Task<StepExecutionResult> ExecuteStepBodyAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        AutomationStepIteration? iteration,
        string? continuationPrompt,
        CancellationToken cancellationToken)
    {
        var execution = step.ExecutionType switch
        {
            AutomationStepExecutionType.AIAssisted => _stepExecutor.ExecuteAIAssistedStepAsync(step, context, cancellationToken, iteration, continuationPrompt),
            AutomationStepExecutionType.Escalation => _escalationService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            AutomationStepExecutionType.HumanInput => _humanInputService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            AutomationStepExecutionType.DelegateToAgent => _delegateService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            AutomationStepExecutionType.Wait => ExecuteWaitStepAsync(step, context, cancellationToken),
            _ => _stepExecutor.ExecuteDirectToolAsync(step, context, cancellationToken, iteration)
        };

        var result = await execution.WaitAsync(cancellationToken);

        return !result.Success && context.TimedOut
            ? StepExecutionResult.CreateFailure(CreateTimeoutMessage(context))
            : result;
    }

    private async Task<StepExecutionResult> ExecuteWaitStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (step.WaitSeconds is { } seconds)
        {
            await Task.Delay(
                TimeSpan.FromSeconds(Math.Clamp(seconds, 1, AgentRunLimits.MaxStepTimeoutSeconds)),
                cancellationToken
            );
        }

        if (string.IsNullOrWhiteSpace(step.WaitUntilCondition))
        {
            return StepExecutionResult.CreateSuccess("The wait finished.");
        }

        var timeout = TimeSpan.FromSeconds(
            Math.Clamp(
                step.WaitTimeoutSeconds ?? AgentRunLimits.MaxStepTimeoutSeconds,
                1,
                AgentRunLimits.MaxStepTimeoutSeconds
            )
        );
        var pollInterval = TimeSpan.FromSeconds(2);
        var stopwatch = Stopwatch.StartNew();

        while (true)
        {
            var condition = _promptBuilder.RenderText(step.WaitUntilCondition, context);

            if (_conditionEvaluator.EvaluateCondition(condition, context))
            {
                return StepExecutionResult.CreateSuccess($"The wait condition was met after {stopwatch.Elapsed.TotalSeconds:0} seconds.");
            }

            var remaining = timeout - stopwatch.Elapsed;

            if (remaining <= TimeSpan.Zero)
            {
                return StepExecutionResult.CreateFailure($"The wait condition was not met within {timeout.TotalSeconds:0} seconds.");
            }

            await Task.Delay(remaining < pollInterval ? remaining : pollInterval, cancellationToken);
        }
    }

    private static string DescribeIteration(StepExecutionResult result, int index) =>
        $"Item {index + 1}: " + (result.Success
            ? result.Result.Truncate(AgentRunLimits.MaxOutputSummaryLength)
            : result.Skipped
                ? $"Skipped ({result.ErrorMessage})"
                : $"Failed: {result.ErrorMessage}");

    private static StepExecutionResult AggregateForEachResults(int itemCount, List<StepExecutionResult> results)
    {
        if (results.Count == 0)
        {
            return StepExecutionResult.CreateSuccess("The for-each step had no items to process.");
        }

        var output = string.Join("\n---\n", results.Select(DescribeIteration));

        var failureIndex = results.FindIndex(r => !r.Success && !r.Skipped);

        var aggregate = failureIndex < 0
            ? StepExecutionResult.CreateSuccess(output)
            : StepExecutionResult.CreateFailure($"Item {failureIndex + 1} of {itemCount} failed: {results[failureIndex].ErrorMessage}\n{output}");

        aggregate.ToolsUsed = results.SelectMany(r => r.ToolsUsed).Distinct().ToList();
        aggregate.RetryCount = results.Max(r => r.RetryCount);
        aggregate.SideEffectCompleted = results.Any(r => r.SideEffectCompleted);
        aggregate.ChildRunIds = results.SelectMany(r => r.ChildRunIds).Distinct().ToList();

        return aggregate;
    }

    private static string CreateTimeoutMessage(AutomationExecutionContext context) =>
        $"The automation timed out after {context.Automation.Timeout?.TotalSeconds:0} seconds";

    private async Task<StepExecutionResult> ExecuteStepWithRetryAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        var maxRetries = context.Automation.MaxRetries;
        var maxGoalRounds = GetMaxGoalRounds(step);
        var retryCount = 0;
        var goalRound = 0;
        string? continuationPrompt = null;

        while (true)
        {
            var result = await ExecuteStepAttemptAsync(context, step, continuationPrompt, cancellationToken);
            result.RetryCount = retryCount;

            if (!result.Success)
            {
                if (retryCount >= maxRetries || cancellationToken.IsCancellationRequested)
                {
                    return result;
                }

                if (result.SideEffectCompleted && !result.SideEffectsReplayable)
                {
                    result.ErrorMessage += " The step is not retried because a tool had already changed something outside the agent.";
                    step.ErrorMessage = result.ErrorMessage;

                    return result;
                }

                retryCount++;
                continuationPrompt = _promptBuilder.CreateRetryPrompt(result.ErrorMessage);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount)), cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return result;
                }

                continue;
            }

            if (maxGoalRounds == 0)
            {
                return result;
            }

            bool goalMet;

            try
            {
                goalMet = IsGoalMet(step, context);
            }
            catch (Exception ex) when (ex is AutomationConditionException or HandlebarsException)
            {
                return FailGoal(step, context, result, $"The goal condition '{step.GoalCondition}' could not be evaluated: {ex.Message}");
            }

            if (goalMet)
            {
                return result;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return FailGoal(step, context, result, "The run was cancelled before the goal was met.");
            }

            if (result.SideEffectCompleted && !result.SideEffectsReplayable)
            {
                return FailGoal(step, context, result, "The goal was not met, but the step is not continued because a tool had already changed something outside the agent.");
            }

            if (goalRound >= maxGoalRounds)
            {
                return FailGoal(step, context, result, $"The goal was not met after {maxGoalRounds} extra round(s). Goal: {step.GoalCondition}");
            }

            goalRound++;
            continuationPrompt = _promptBuilder.CreateGoalPrompt(step, result, goalRound, maxGoalRounds);
        }
    }

    private static int GetMaxGoalRounds(AutomationStepDto step) =>
        step.ExecutionType == AutomationStepExecutionType.AIAssisted && !string.IsNullOrWhiteSpace(step.GoalCondition)
            ? Math.Clamp(step.MaxGoalRounds ?? 1, 1, AgentRunLimits.MaxStepIterations)
            : 0;

    private bool IsGoalMet(AutomationStepDto step, AutomationExecutionContext context)
    {
        var condition = _promptBuilder.RenderText(step.GoalCondition!, context);

        return _conditionEvaluator.EvaluateCondition(condition, context);
    }

    private static StepExecutionResult FailGoal(
        AutomationStepDto step,
        AutomationExecutionContext context,
        StepExecutionResult lastResult,
        string message)
    {
        var failure = StepExecutionResult.CreateFailure(message, lastResult.Duration);
        failure.RetryCount = lastResult.RetryCount;
        failure.ChatHistory = lastResult.ChatHistory;
        failure.ToolsUsed = lastResult.ToolsUsed;
        failure.SideEffectCompleted = lastResult.SideEffectCompleted;
        failure.SideEffectsReplayable = lastResult.SideEffectsReplayable;

        step.Status = AgentStepStatus.Failed;
        step.Result = lastResult.Result;
        step.ErrorMessage = message;
        context.StepResults[step.Order] = failure;

        return failure;
    }

    private static TimeSpan? ResolveStepTimeout(AutomationStepDto step, AutomationExecutionContext context)
    {
        if (step.TimeoutSeconds is not { } seconds || seconds <= 0)
        {
            return null;
        }

        var timeout = TimeSpan.FromSeconds(Math.Min(seconds, AgentRunLimits.MaxStepTimeoutSeconds));
        var automationTimeout = context.Automation.Timeout;

        return automationTimeout is { } limit && limit > TimeSpan.Zero && limit < timeout ? limit : timeout;
    }

    private static bool IsStepTimeout(CancellationTokenSource? stepTimeoutSource, CancellationToken cancellationToken) =>
        stepTimeoutSource is { IsCancellationRequested: true } && !cancellationToken.IsCancellationRequested;

    private static string CreateStepTimeoutMessage(AutomationStepDto step, TimeSpan timeout) =>
        $"The step '{step.Name}' timed out after {timeout.TotalSeconds:0} seconds";

    private bool CheckStepDependencies(AutomationStepDto step, AutomationExecutionContext context, out int? unsatisfiedStep)
    {
        unsatisfiedStep = null;

        if (step.Dependencies.Count == 0)
        {
            return true;
        }

        foreach (var dependency in step.Dependencies)
        {
            if (context.Automation.Steps.All(s => s.Order != dependency))
            {
                unsatisfiedStep = dependency;
                return false;
            }

            if (!context.StepResults.TryGetValue(dependency, out var result) || !result.Success)
            {
                unsatisfiedStep = dependency;
                return false;
            }
        }

        return true;
    }
}