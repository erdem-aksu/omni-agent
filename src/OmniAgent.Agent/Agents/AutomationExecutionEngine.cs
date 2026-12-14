using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents.Execution;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationExecutionEngine : IAutomationExecutionEngine, ITransientDependency
{
    private readonly AutomationStepConditionEvaluator _conditionEvaluator;
    private readonly AutomationStepExecutor _stepExecutor;

    public AutomationExecutionEngine(
        AutomationStepConditionEvaluator conditionEvaluator,
        AutomationStepExecutor stepExecutor)
    {
        _conditionEvaluator = conditionEvaluator;
        _stepExecutor = stepExecutor;
    }

    public async Task<AutomationExecutionResult> ExecuteAutomationAsync(
        AutomationExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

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

            var result = AutomationExecutionResult.CreateFailure(stepResults, ex.Message);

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
            if (!CheckStepDependencies(step, context, out var unsatisfiedStep))
            {
                var skippedResult = StepExecutionResult.CreateSkipped($"Not all dependencies are satisfied. Unsatisfied step: {unsatisfiedStep}");
                context.StepResults[step.Order] = skippedResult;
                step.Status = AutomationStepStatus.Skipped;
                continue;
            }

            if (!await _conditionEvaluator.CheckStepConditionAsync(step, context))
            {
                var skippedResult = StepExecutionResult.CreateSkipped("Condition not met");
                context.StepResults[step.Order] = skippedResult;
                step.Status = AutomationStepStatus.Skipped;
                continue;
            }

            context.CurrentStepIndex = step.Order;

            var stepResult = await ExecuteStepWithRetryAsync(step, context, cancellationToken);

            if (!stepResult.Success && !context.Automation.ContinueOnStepFailure)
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
    }

    private async Task<StepExecutionResult> ExecuteParallelStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        Dictionary<int, Task<StepExecutionResult>> stepTasks,
        CancellationToken cancellationToken)
    {
        var dependencyTasks = step.Dependencies.Select(dep => stepTasks[dep]).ToArray();
        if (dependencyTasks.Length > 0)
        {
            await Task.WhenAll(dependencyTasks);
        }

        if (!CheckStepDependencies(step, context, out var unsatisfiedStep))
        {
            var skippedResult = StepExecutionResult.CreateSkipped($"Not all dependencies are satisfied. Unsatisfied step: {unsatisfiedStep}");
            context.StepResults[step.Order] = skippedResult;
            step.Status = AutomationStepStatus.Skipped;
            return skippedResult;
        }

        if (!await _conditionEvaluator.CheckStepConditionAsync(step, context))
        {
            var skippedResult = StepExecutionResult.CreateSkipped("Condition not met");
            context.StepResults[step.Order] = skippedResult;
            step.Status = AutomationStepStatus.Skipped;
            return skippedResult;
        }

        return await ExecuteStepWithRetryAsync(step, context, cancellationToken);
    }

    public async Task<StepExecutionResult> ExecuteStepAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            step.Status = AutomationStepStatus.InProgress;
            step.StartTime = DateTime.UtcNow;

            StepExecutionResult result;

            if (step.ExecutionType == AutomationStepExecutionType.AIAssisted)
            {
                result = await _stepExecutor.ExecuteAIAssistedStepAsync(step, context, cancellationToken);
            }
            else
            {
                result = await _stepExecutor.ExecuteDirectToolAsync(step, context, cancellationToken);
            }

            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;

            step.Status = result.Success ? AutomationStepStatus.Completed : AutomationStepStatus.Failed;
            step.EndTime = DateTime.UtcNow;
            step.Result = result.Result;
            step.ErrorMessage = result.ErrorMessage;

            context.StepResults[step.Order] = result;

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            step.Status = AutomationStepStatus.Failed;
            step.EndTime = DateTime.UtcNow;
            step.ErrorMessage = ex.Message;

            var failureResult = StepExecutionResult.CreateFailure(ex.Message, stopwatch.Elapsed);
            context.StepResults[step.Order] = failureResult;

            return failureResult;
        }
    }

    private async Task<StepExecutionResult> ExecuteStepWithRetryAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken)
    {
        var maxRetries = context.Automation.MaxRetries;
        var retryCount = 0;

        while (retryCount <= maxRetries)
        {
            try
            {
                var result = await ExecuteStepAsync(context, step, cancellationToken);
                if (result.Success || retryCount >= maxRetries)
                {
                    result.RetryCount = retryCount;
                    return result;
                }

                retryCount++;

                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount)), cancellationToken);
            }
            catch (Exception ex)
            {
                if (retryCount >= maxRetries)
                {
                    return StepExecutionResult.CreateFailure($"Failed after {retryCount} retries: {ex.Message}");
                }

                retryCount++;

                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount)), cancellationToken);
            }
        }

        return StepExecutionResult.CreateFailure($"Failed after {maxRetries} retries");
    }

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