using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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

        var tracker = new AutomationRunTracker(
            new AutomationRunBudget(context.Automation.MaxTokens, context.Automation.MaxToolCalls),
            _ => runSource.Cancel()
        );
        context.RunTracker = tracker;

        using var runScope = AutomationRunContext.Begin(context.Automation.Id, tracker);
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

        if (result.Status == AutomationRunStatus.BudgetExceeded)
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
        foreach (var step in context.Automation.Steps.OrderBy(s => s.Order))
        {
            cancellationToken.ThrowIfCancellationRequested();

            StepExecutionResult stepResult;

            if (context.ResumedStepOrders.Contains(step.Order))
            {
                stepResult = GetResumedResult(context, step);

                if (!stepResult.Success && !ShouldContinueAfterStep(step, context))
                {
                    break;
                }

                continue;
            }

            if (await TryBlockStepAsync(step, context) is { } blockedResult)
            {
                stepResult = blockedResult;
            }
            else
            {
                context.CurrentStepIndex = step.Order;
                stepResult = await ExecuteStepWithRetryAsync(step, context, cancellationToken);
            }

            if (stepResult.Skipped)
            {
                continue;
            }

            await ApplyStepErrorPolicyAsync(step, stepResult, context, cancellationToken);

            if (!stepResult.Success && !ShouldContinueAfterStep(step, context))
            {
                break;
            }
        }
    }

    private async Task ExecuteParallelStepsAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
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
            step.Status = AutomationStepStatus.Skipped;
        }
        else
        {
            step.Status = AutomationStepStatus.Failed;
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
        string? previousError,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        using var runScope = AutomationRunContext.Begin(context.Automation.Id, stepOrder: step.Order);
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
            step.Status = AutomationStepStatus.InProgress;
            step.StartTime = DateTime.UtcNow;

            var result = await ExecuteStepIterationsAsync(context, step, previousError, stepToken);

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

            step.Status = result.Success ? AutomationStepStatus.Completed : AutomationStepStatus.Failed;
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

            step.Status = AutomationStepStatus.Failed;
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
        string? previousError,
        CancellationToken cancellationToken)
    {
        var items = _promptBuilder.ResolveForEachItems(step, context);

        if (items == null)
        {
            return await ExecuteStepBodyAsync(context, step, null, previousError, cancellationToken);
        }

        if (items.Count > AutomationRunLimits.MaxStepIterations)
        {
            return StepExecutionResult.CreateFailure(
                $"The for-each step resolved to {items.Count} items, more than the limit of {AutomationRunLimits.MaxStepIterations}."
            );
        }

        var results = new List<StepExecutionResult>(items.Count);

        foreach (var iteration in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await ExecuteStepBodyAsync(context, step, iteration, previousError, cancellationToken);
            results.Add(result);

            if (!result.Success && !result.Skipped)
            {
                break;
            }
        }

        return AggregateForEachResults(items.Count, results);
    }

    private async Task<StepExecutionResult> ExecuteStepBodyAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        AutomationStepIteration? iteration,
        string? previousError,
        CancellationToken cancellationToken)
    {
        var execution = step.ExecutionType switch
        {
            AutomationStepExecutionType.AIAssisted => _stepExecutor.ExecuteAIAssistedStepAsync(step, context, cancellationToken, iteration, previousError),
            AutomationStepExecutionType.Escalation => _escalationService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            AutomationStepExecutionType.HumanInput => _humanInputService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            AutomationStepExecutionType.DelegateToAgent => _delegateService.ExecuteStepAsync(step, context, cancellationToken, iteration),
            _ => _stepExecutor.ExecuteDirectToolAsync(step, context, cancellationToken, iteration)
        };

        var result = await execution.WaitAsync(cancellationToken);

        return !result.Success && context.TimedOut
            ? StepExecutionResult.CreateFailure(CreateTimeoutMessage(context))
            : result;
    }

    private static string DescribeIteration(StepExecutionResult result, int index) =>
        $"Item {index + 1}: " + (result.Success
            ? result.Result.Truncate(AutomationRunLimits.MaxOutputSummaryLength)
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

    private static AutomationRunStatus ResolveStatus(
        AutomationExecutionResult result,
        AutomationExecutionContext context,
        AutomationRunTracker tracker,
        CancellationToken cancellationToken)
    {
        if (result.Success)
        {
            return AutomationRunStatus.Completed;
        }

        if (tracker.ExceededReason != null)
        {
            return AutomationRunStatus.BudgetExceeded;
        }

        if (context.TimedOut)
        {
            return AutomationRunStatus.TimedOut;
        }

        return cancellationToken.IsCancellationRequested ? AutomationRunStatus.Cancelled : AutomationRunStatus.Failed;
    }

    private static string? ResolveError(
        AutomationExecutionResult result,
        AutomationExecutionContext context,
        AutomationRunTracker tracker) =>
        result.Status switch
        {
            AutomationRunStatus.Completed => null,
            AutomationRunStatus.BudgetExceeded => tracker.ExceededReason,
            AutomationRunStatus.TimedOut => CreateTimeoutMessage(context),
            AutomationRunStatus.Cancelled => "The run was cancelled.",
            _ => result.StepResults.FirstOrDefault(x => x is { Success: false, Skipped: false })?.ErrorMessage ?? result.Message
        };

    private async Task<StepExecutionResult> ExecuteStepWithRetryAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        var maxRetries = context.Automation.MaxRetries;
        var retryCount = 0;
        string? previousError = null;

        while (true)
        {
            var result = await ExecuteStepAttemptAsync(context, step, previousError, cancellationToken);
            result.RetryCount = retryCount;

            if (result.Success || retryCount >= maxRetries || cancellationToken.IsCancellationRequested)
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
            previousError = result.ErrorMessage;

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount)), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return result;
            }
        }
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

        step.Status = result.Success ? AutomationStepStatus.Completed : AutomationStepStatus.Failed;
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

        var timeout = TimeSpan.FromSeconds(Math.Min(seconds, AutomationRunLimits.MaxStepTimeoutSeconds));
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