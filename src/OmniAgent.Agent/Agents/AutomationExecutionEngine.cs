using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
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

    public async Task<AutomationExecutionResult> ExecuteAutomationAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        using var timeoutSource = context.Automation.Timeout is { } timeout && timeout > TimeSpan.Zero
            ? new CancellationTokenSource(timeout)
            : new CancellationTokenSource();
        using var runSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        using var timeoutRegistration = timeoutSource.Token.Register(() => context.TimedOut = true);

        var tracker = new AgentRunTracker(
            new AgentRunBudget(context.Automation.MaxTokens, context.Automation.MaxToolCalls),
            _ => runSource.Cancel()
        );
        context.RunTracker = tracker;

        using var runScope = AgentRunContext.Begin(context.Automation.Id, tracker, ownerUserId: context.Automation.UserId);
        using var activity = AutomationTelemetry.Source.StartActivity("automation.run");
        activity?.SetTag("automation.id", context.Automation.Id);
        activity?.SetTag("automation.name", context.Automation.Name);
        activity?.SetTag("automation.run.id", context.RunId);
        activity?.SetTag("automation.trigger", context.Automation.Type.ToString());

        var result = await RunStepsAsync(context, stopwatch, runSource.Token);

        result.Status = ResolveStatus(result, context, tracker, cancellationToken);
        result.ErrorMessage = ResolveError(result, context, tracker);

        activity?.SetTag("automation.run.status", result.Status.ToString());
        activity?.SetTag("automation.run.tokens", tracker.Tokens);
        activity?.SetTag("automation.run.tool_calls", tracker.ToolCallCount);

        if (!result.Success)
        {
            activity?.SetStatus(ActivityStatusCode.Error, result.ErrorMessage);
        }

        if (result.Status == AgentRunStatus.BudgetExceeded)
        {
            _escalationService.Notify(context.Automation, $"The run was stopped. {result.ErrorMessage}");
        }

        return result;
    }

    private async Task<AutomationExecutionResult> RunStepsAsync(
        AutomationExecutionContext context,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        try
        {
            context.Automation.Status = AutomationStatus.InProgress;

            await ExecuteMultiStepAutomationAsync(context, cancellationToken);

            var stepResultsDict = context.StepResults.OrderBy(kvp => kvp.Key).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
            var stepResults = stepResultsDict.Values.ToList();

            stopwatch.Stop();

            var messageBuilder = new StringBuilder();
            foreach (var kvp in stepResultsDict)
            {
                if (messageBuilder.Length > 0)
                {
                    messageBuilder.Append("\n---\n");
                }

                messageBuilder.Append($"Step {kvp.Key}: {(kvp.Value.Success ? "Completed" : kvp.Value.Skipped ? "Skipped" : "Failed")}");

                if (kvp.Value is { Success: false, Skipped: false })
                {
                    messageBuilder.Append($"\n{kvp.Value.ErrorMessage ?? "Unknown error"}");
                }

                if (kvp.Value.ToolsUsed.Count > 0)
                {
                    messageBuilder.Append($"\nTools used: {kvp.Value.ToolsUsed.JoinAsString(", ")}");
                }
            }

            var message = messageBuilder.ToString();

            var result = stepResults.All(r => r.Success || r.Skipped)
                ? AutomationExecutionResult.CreateSuccess(stepResults, message)
                : AutomationExecutionResult.CreateFailure(stepResults, message);

            result.StartTime = context.ExecutionStartTime;
            result.TotalDuration = stopwatch.Elapsed;

            context.Automation.Status = result.Success ? AutomationStatus.Completed : AutomationStatus.Failed;
            context.Automation.LastExecution = DateTime.UtcNow;

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            context.Automation.Status = AutomationStatus.Failed;

            var stepResults = context.StepResults.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value).ToList();

            var result = AutomationExecutionResult.CreateFailure(stepResults, context.TimedOut ? CreateTimeoutMessage(context) : ex.Message);

            result.StartTime = context.ExecutionStartTime;
            result.TotalDuration = stopwatch.Elapsed;

            return result;
        }
    }

    private async Task ExecuteMultiStepAutomationAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (context.Automation.Steps.Select(s => s.Order).Distinct().Count() != context.Automation.Steps.Count)
        {
            throw new InvalidOperationException("Step orders must be unique.");
        }

        switch (context.Automation.StepMode)
        {
            case StepExecutionMode.Sequential:
                await ExecuteSequentialStepsAsync(context, cancellationToken);
                break;
            case StepExecutionMode.Parallel:
                await ExecuteParallelStepsAsync(context, cancellationToken);
                break;
            default:
                throw new ArgumentException($"Unknown step execution mode: {context.Automation.StepMode}");
        }
    }

    private async Task ExecuteSequentialStepsAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        var steps = context.Automation.Steps.OrderBy(s => s.Order).ToList();
        var indexByOrder = steps.Select((step, index) => (step.Order, Index: index)).ToDictionary(x => x.Order, x => x.Index);
        var index = 0;

        while (index < steps.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var step = steps[index];

            if (step.LoopEndOrder is { } loopEndOrder)
            {
                if (context.LoopStack.Count > 0)
                {
                    throw new InvalidOperationException("Loops cannot be nested.");
                }

                var exitIndex = indexByOrder.TryGetValue(loopEndOrder, out var endIndex) ? endIndex + 1 : steps.Count;
                var blockedResult = await TryBlockStepAsync(step, context);

                if (blockedResult != null)
                {
                    if (!blockedResult.Skipped)
                    {
                        await ApplyStepErrorPolicyAsync(step, blockedResult, context, cancellationToken);

                        if (!ShouldContinueAfterStep(step, context))
                        {
                            break;
                        }
                    }

                    index = exitIndex;
                    continue;
                }

                step.StartTime = DateTime.UtcNow;
                context.LoopStack.Add(
                    new AutomationLoopFrame
                    {
                        LoopStepOrder = step.Order,
                        EndOrder = loopEndOrder,
                        MaxIterations = Math.Clamp(step.MaxIterations ?? 1, 1, AgentRunLimits.MaxLoopIterations),
                        UntilCondition = step.UntilCondition
                    }
                );
                index++;
                continue;
            }

            StepExecutionResult stepResult;

            if (context.ResumedStepOrders.Contains(step.Order))
            {
                stepResult = GetResumedResult(context, step);
            }
            else if (await TryBlockStepAsync(step, context) is { } blockedStepResult)
            {
                stepResult = blockedStepResult;
            }
            else
            {
                context.CurrentStepIndex = step.Order;
                stepResult = await ExecuteStepWithRetryAsync(step, context, cancellationToken);
            }

            var isLoopEnd = context.LoopStack.Count > 0 && step.Order == context.LoopStack[^1].EndOrder;

            if (!stepResult.Skipped)
            {
                await ApplyStepErrorPolicyAsync(step, stepResult, context, cancellationToken);
            }

            var continueRun = stepResult.Success || stepResult.Skipped || ShouldContinueAfterStep(step, context);

            if (isLoopEnd)
            {
                if (!continueRun)
                {
                    break;
                }

                if (await AdvanceLoopAsync(context, indexByOrder, cancellationToken) is { } nextIndex)
                {
                    index = nextIndex;
                }
                else
                {
                    index++;
                }

                continue;
            }

            if (!continueRun)
            {
                break;
            }

            index++;
        }
    }

    private async Task<int?> AdvanceLoopAsync(
        AutomationExecutionContext context,
        Dictionary<int, int> indexByOrder,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var frame = context.LoopStack[^1];
        var iteration = new AutomationLoopIteration
        {
            LoopStepOrder = frame.LoopStepOrder,
            Index = frame.Index,
            StepResults = context.StepResults
                .Where(r => r.Key > frame.LoopStepOrder && r.Key <= frame.EndOrder)
                .ToDictionary(r => r.Key, r => r.Value)
        };

        frame.Iterations.Add(iteration);
        context.LoopIterations.Add(iteration);

        bool untilMet;

        try
        {
            untilMet = IsLoopUntilConditionMet(frame, context);
        }
        catch (AutomationConditionException ex)
        {
            var loopStep = context.Automation.Steps.First(s => s.Order == frame.LoopStepOrder);
            var failureResult = StepExecutionResult.CreateFailure(ex.Message);
            CompleteLoop(context, frame, failureResult);
            await ApplyStepErrorPolicyAsync(loopStep, failureResult, context, cancellationToken);

            if (!ShouldContinueAfterStep(loopStep, context))
            {
                throw;
            }

            return null;
        }

        if (untilMet || frame.Iterations.Count >= frame.MaxIterations)
        {
            CompleteLoop(context, frame, StepExecutionResult.CreateSuccess(CreateLoopSummary(frame)));
            return null;
        }

        frame.Index++;

        return indexByOrder[frame.LoopStepOrder] + 1;
    }

    private bool IsLoopUntilConditionMet(AutomationLoopFrame frame, AutomationExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(frame.UntilCondition))
        {
            return false;
        }

        var condition = _promptBuilder.RenderText(frame.UntilCondition, context);

        return _conditionEvaluator.EvaluateCondition(condition, context);
    }

    private static void CompleteLoop(AutomationExecutionContext context, AutomationLoopFrame frame, StepExecutionResult result)
    {
        context.LoopStack.RemoveAt(context.LoopStack.Count - 1);

        var step = context.Automation.Steps.FirstOrDefault(s => s.Order == frame.LoopStepOrder);

        if (step != null)
        {
            step.Status = result.Success ? AgentStepStatus.Completed : AgentStepStatus.Failed;
            step.EndTime = DateTime.UtcNow;
            step.Result = result.Result;
            step.ErrorMessage = result.ErrorMessage;
        }

        context.StepResults[frame.LoopStepOrder] = result;
    }

    private static string CreateLoopSummary(AutomationLoopFrame frame)
    {
        var lastIteration = frame.Iterations[^1];
        var lastResults = string.Join(
            "\n",
            lastIteration.StepResults
                .OrderBy(r => r.Key)
                .Select(r => $"Step {r.Key}: {(r.Value.Success ? r.Value.Result : r.Value.ErrorMessage)}")
        );

        return $"The loop ran {frame.Iterations.Count} iteration(s). Last iteration results:\n{lastResults}"
            .Truncate(AgentRunLimits.MaxOutputSummaryLength);
    }

    private async Task ExecuteParallelStepsAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (context.Automation.Steps.Any(s => s.LoopEndOrder.HasValue))
        {
            throw new InvalidOperationException("Loops are only supported in sequential step mode.");
        }

        if (HasCircularDependencies(context.Automation.Steps))
        {
            throw new InvalidOperationException("Circular dependencies detected in steps. Cannot execute in parallel.");
        }

        var stepTasks = new Dictionary<int, Task<StepExecutionResult>>();

        foreach (var step in context.Automation.Steps.OrderBy(s => s.Order))
        {
            var task = ExecuteParallelStepAsync(step, context, stepTasks, cancellationToken);
            stepTasks[step.Order] = task;
        }

        await Task.WhenAll(stepTasks.Values);

        foreach (var step in context.Automation.Steps.OrderBy(s => s.Order))
        {
            var stepResult = await stepTasks[step.Order];

            if (!stepResult.Success && !stepResult.Skipped && !context.ResumedStepOrders.Contains(step.Order))
            {
                await ApplyStepErrorPolicyAsync(step, stepResult, context, cancellationToken);
            }
        }
    }

    private async Task<StepExecutionResult> ExecuteParallelStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        Dictionary<int, Task<StepExecutionResult>> stepTasks,
        CancellationToken cancellationToken)
    {
        if (context.ResumedStepOrders.Contains(step.Order))
        {
            return GetResumedResult(context, step);
        }

        var dependencyTasks = step.Dependencies.Select(dep => stepTasks[dep]).ToArray();
        if (dependencyTasks.Length > 0)
        {
            await Task.WhenAll(dependencyTasks);
        }

        return await TryBlockStepAsync(step, context) ?? await ExecuteStepWithRetryAsync(step, context, cancellationToken);
    }

    private async Task<StepExecutionResult?> TryBlockStepAsync(AutomationStepDto step, AutomationExecutionContext context)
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
                if (await _conditionEvaluator.CheckStepConditionAsync(step, context))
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

    public async Task<StepExecutionResult> ExecuteStepAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        CancellationToken cancellationToken = default) =>
        await ExecuteStepAttemptAsync(context, step, null, cancellationToken);

    private async Task<StepExecutionResult> ExecuteStepAttemptAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        string? continuationPrompt,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        using var runScope = AgentRunContext.Begin(context.Automation.Id, stepOrder: step.Order, ownerUserId: context.Automation.UserId);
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

    private static AgentRunStatus ResolveStatus(
        AutomationExecutionResult result,
        AutomationExecutionContext context,
        AgentRunTracker tracker,
        CancellationToken cancellationToken)
    {
        if (result.Success)
        {
            return AgentRunStatus.Completed;
        }

        if (tracker.ExceededReason != null)
        {
            return AgentRunStatus.BudgetExceeded;
        }

        if (context.TimedOut)
        {
            return AgentRunStatus.TimedOut;
        }

        return cancellationToken.IsCancellationRequested ? AgentRunStatus.Cancelled : AgentRunStatus.Failed;
    }

    private static string? ResolveError(
        AutomationExecutionResult result,
        AutomationExecutionContext context,
        AgentRunTracker tracker) =>
        result.Status switch
        {
            AgentRunStatus.Completed => null,
            AgentRunStatus.BudgetExceeded => tracker.ExceededReason,
            AgentRunStatus.TimedOut => CreateTimeoutMessage(context),
            AgentRunStatus.Cancelled => "The run was cancelled.",
            _ => result.StepResults.FirstOrDefault(x => x is { Success: false, Skipped: false })?.ErrorMessage ?? result.Message
        };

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

    private async Task ApplyStepErrorPolicyAsync(
        AutomationStepDto step,
        StepExecutionResult stepResult,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (stepResult.Success || stepResult.Skipped)
        {
            return;
        }

        switch (step.ErrorPolicy)
        {
            case AutomationStepErrorPolicy.Continue:
                AppendPolicyNote(step, stepResult, " The run continued because of the step's Continue error policy.");
                break;
            case AutomationStepErrorPolicy.Compensate:
                await RunCompensationAsync(step, stepResult, context, cancellationToken);
                break;
        }
    }

    private async Task RunCompensationAsync(
        AutomationStepDto step,
        StepExecutionResult stepResult,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (step.CompensateStepOrder is not { } compensateOrder
            || context.Automation.Steps.FirstOrDefault(s => s.Order == compensateOrder && s.Order != step.Order) is not { } compensationStep)
        {
            AppendPolicyNote(step, stepResult, " The step has no valid compensation step, so nothing was compensated.");

            return;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            AppendPolicyNote(step, stepResult, $" The compensation step {compensateOrder} was not run because the run was cancelled.");

            return;
        }

        if (context.ResumedStepOrders.Contains(compensationStep.Order))
        {
            AppendPolicyNote(step, stepResult, $" The compensation step {compensateOrder} was not run again because it already ran in the original run.");

            return;
        }

        var compensationResult = await ExecuteStepWithRetryAsync(compensationStep, context, cancellationToken);

        AppendPolicyNote(
            step,
            stepResult,
            compensationResult.Success
                ? $" Compensation step {compensateOrder} ('{compensationStep.Name}') completed."
                : $" Compensation step {compensateOrder} ('{compensationStep.Name}') failed: {compensationResult.ErrorMessage ?? "Unknown error"}"
        );
    }

    private static StepExecutionResult GetResumedResult(AutomationExecutionContext context, AutomationStepDto step)
    {
        var result = context.StepResults[step.Order];

        step.Status = result.Success ? AgentStepStatus.Completed : AgentStepStatus.Failed;
        step.ErrorMessage = result.ErrorMessage;

        if (!result.Success && result.SideEffectCompleted)
        {
            result.ErrorMessage += " The step was not run again because it had already changed something outside the agent.";
            step.ErrorMessage = result.ErrorMessage;
        }

        return result;
    }

    private static void AppendPolicyNote(AutomationStepDto step, StepExecutionResult stepResult, string note)
    {
        stepResult.ErrorMessage = $"{stepResult.ErrorMessage}{note}";
        step.ErrorMessage = stepResult.ErrorMessage;
    }

    private static bool ShouldContinueAfterStep(AutomationStepDto step, AutomationExecutionContext context) =>
        step.ErrorPolicy switch
        {
            AutomationStepErrorPolicy.Continue => true,
            AutomationStepErrorPolicy.Compensate => false,
            _ => context.Automation.ContinueOnStepFailure
        };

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

    private bool HasCircularDependencies(IReadOnlyList<AutomationStepDto> steps)
    {
        var graph = steps.ToDictionary(s => s.Order, s => s.Dependencies);
        var visited = new HashSet<int>();
        var recursionStack = new HashSet<int>();

        return graph.Keys.Any(Dfs);

        bool Dfs(int order)
        {
            if (recursionStack.Contains(order))
            {
                return true;
            }

            if (visited.Contains(order))
            {
                return false;
            }

            visited.Add(order);
            recursionStack.Add(order);

            if (graph[order].Any(Dfs))
            {
                return true;
            }

            recursionStack.Remove(order);
            return false;
        }
    }
}