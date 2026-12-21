using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Execution;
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
    private readonly IClock _clock;

    public DispatchedStepExecutor(
        IAutomationExecutionEngine executionEngine,
        IAgentRunAppService automationRunAppService,
        AgentRunCancellationRegistry runCancellations,
        AgentStepRunRegistry runRegistry,
        AgentStepCapacityGuard capacity,
        IClock clock)
    {
        _executionEngine = executionEngine;
        _automationRunAppService = automationRunAppService;
        _runCancellations = runCancellations;
        _runRegistry = runRegistry;
        _capacity = capacity;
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
                if (!_capacity.TryAcquire())
                {
                    return AgentStepDispatchResultDto.CreateBusy(dispatch.RunId, "The agent is busy; the step will be retried.");
                }

                try
                {
                    return await ExecuteCoreAsync(dispatch, kernel, agent, cancellationToken);
                }
                finally
                {
                    _capacity.Release();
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
        var runCancellation = _runCancellations.Register(dispatch.RunId, cancellationToken);

        try
        {
            await ReportRunAsync(AgentRunReport.CreateStarted(context));

            StepExecutionResult stepResult;

            try
            {
                stepResult = await _executionEngine.ExecuteStepAsync(context, dispatch.Step, runCancellation);
            }
            catch (Exception ex)
            {
                stepResult = StepExecutionResult.CreateFailure(ex.Message);
                context.StepResults[dispatch.Step.Order] = stepResult;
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
            Kernel = kernel,
            Agent = agent,
            Automation = new AutomationDto
            {
                Id = dispatch.AutomationId,
                AgentId = dispatch.SourceAgentId,
                Name = dispatch.AutomationName,
                Description = dispatch.Step.Description ?? dispatch.AutomationName,
                Type = dispatch.AutomationType,
                Steps = [dispatch.Step],
                MaxModelRequestsPerStep = dispatch.MaxModelRequestsPerStep,
                DryRun = dispatch.DryRun
            },
            IsDryRun = dispatch.DryRun,
            ExecutionStartTime = _clock.Now
        };

        context.GlobalContext["EventName"] = "StepDispatched";

        var eventData = new Dictionary<string, string?>();

        if (dispatch.ParentRunId is { } parentRunId)
        {
            eventData[AgentRunTriggerKeys.ParentRunId] = parentRunId.ToString();
        }

        context.GlobalContext["EventData"] = eventData;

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
            ToolsUsed = stepResult.ToolsUsed
        };

    private async Task ReportRunAsync(AgentRunDto run)
    {
        try
        {
            await _automationRunAppService.ReportRunForClientAsync(run);
        }
        catch
        {
            // ignore
        }
    }
}