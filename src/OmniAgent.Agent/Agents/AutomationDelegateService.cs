using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Extensions;
using OmniAgent.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Agents;

public class AutomationDelegateService : ITransientDependency
{
    private readonly AutomationStepPromptBuilder _promptBuilder;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly IClock _clock;

    public AutomationDelegateService(
        AutomationStepPromptBuilder promptBuilder,
        IStringLocalizer<OmniAgentResource> localizer,
        IClock clock)
    {
        _promptBuilder = promptBuilder;
        _localizer = localizer;
        _clock = clock;
    }

    public async Task<StepExecutionResult> ExecuteStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken,
        AutomationStepIteration? iteration = null)
    {
        if (context.IsDryRun)
        {
            return StepExecutionResult.CreateSuccess($"DRY RUN: delegation of '{step.Name}' executed successfully");
        }

        AgentRunContext.MarkSideEffect();

        var plugins = context.Kernel.Data.GetValueOrDefaultAs("Plugins", new List<IAgentKernelPlugin>());

        if (plugins.OfType<IAgentMessagingPlugin>().FirstOrDefault() is not { } messaging)
        {
            return StepExecutionResult.CreateFailure(_localizer["DelegateMessagingPluginRequired"]);
        }

        var targetValue = step.Parameters
            .FirstOrDefault(x => x.Name == AutomationStepParameterNames.DelegateTargetAgentId)
            ?.Value;

        if (string.IsNullOrWhiteSpace(targetValue))
        {
            return StepExecutionResult.CreateFailure(_localizer["DelegateTargetRequired"]);
        }

        var renderedTarget = _promptBuilder.RenderText(targetValue, context, iteration);

        if (!Guid.TryParse(renderedTarget, out var targetAgentId))
        {
            return StepExecutionResult.CreateFailure(_localizer["DelegateTargetInvalid"]);
        }

        var taskText = _promptBuilder.RenderText(step.Description ?? step.Name, context, iteration);

        if (string.IsNullOrWhiteSpace(taskText))
        {
            return StepExecutionResult.CreateFailure(_localizer["Validation:Required", _localizer["StepDescription"]]);
        }

        var eventData = context.GlobalContext.GetValueOrDefaultAs("EventData", new Dictionary<string, string?>());
        var depth = (int.TryParse(eventData.GetValueOrDefault("Depth"), out var parentDepth) ? parentDepth : 0) + 1;

        if (depth > AgentDelegationLimits.MaxDepth)
        {
            return StepExecutionResult.CreateFailure(_localizer["AgentTaskMaxDepthExceeded", AgentDelegationLimits.MaxDepth]);
        }

        var timeoutSeconds = ResolveTimeoutSeconds(step, context);

        var delegation = await messaging.DelegateAutomationStepAsync(
            targetAgentId,
            taskText,
            depth,
            timeoutSeconds,
            context.ParentRunId,
            cancellationToken
        );

        var result = CreateResult(delegation, timeoutSeconds);
        result.ChildRunIds = delegation.Runs.Select(x => x.RunId).ToList();

        return result;
    }

    private int ResolveTimeoutSeconds(AutomationStepDto step, AutomationExecutionContext context)
    {
        if (context.Automation.Timeout is not { TotalSeconds: > 0 } timeout)
        {
            return AgentDelegationLimits.DefaultTimeoutSeconds;
        }

        var remaining = (timeout - (_clock.Now - context.ExecutionStartTime)).TotalSeconds;
        var available = Math.Min(remaining, step.TimeoutSeconds ?? remaining);

        // Keep a margin so the step reports its own timeout with the target run ids before the step or run timeout cancels it.
        return (int) Math.Clamp(available - 5, 1, AgentDelegationLimits.MaxTimeoutSeconds);
    }

    private StepExecutionResult CreateResult(AutomationDelegationResult delegation, int timeoutSeconds)
    {
        if (delegation.Success)
        {
            return StepExecutionResult.CreateSuccess(delegation.Result);
        }

        var runIds = delegation.Runs.Count == 0 ? "-" : string.Join(", ", delegation.Runs.Select(x => x.RunId));
        var target = delegation.TargetAgentName ?? delegation.TargetAgentId.ToString();

        if (delegation.Cancelled)
        {
            return StepExecutionResult.CreateFailure(_localizer["DelegateCancelled", runIds]);
        }

        if (delegation.TimedOut)
        {
            return StepExecutionResult.CreateFailure(_localizer["DelegateTimedOut", target, timeoutSeconds, runIds]);
        }

        return StepExecutionResult.CreateFailure(_localizer["DelegateFailed", delegation.ErrorMessage ?? "-", runIds]);
    }
}