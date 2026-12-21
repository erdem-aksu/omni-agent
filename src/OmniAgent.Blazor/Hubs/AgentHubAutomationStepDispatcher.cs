using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Hubs;

public class AgentHubAutomationStepDispatcher : IAutomationStepDispatcher, ITransientDependency
{
    private readonly IHubContext<AgentHub> _hubContext;
    private readonly AgentConnectionManager _connectionManager;
    private readonly IAgentDelegationTargetResolver _targetResolver;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly ILogger<AgentHubAutomationStepDispatcher> _logger;

    public AgentHubAutomationStepDispatcher(
        IHubContext<AgentHub> hubContext,
        AgentConnectionManager connectionManager,
        IAgentDelegationTargetResolver targetResolver,
        IStringLocalizer<OmniAgentResource> localizer,
        ILogger<AgentHubAutomationStepDispatcher> logger)
    {
        _hubContext = hubContext;
        _connectionManager = connectionManager;
        _targetResolver = targetResolver;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<AutomationStepDispatchResult> DispatchAsync(
        Guid ownerUserId,
        AgentStepDispatchDto input,
        CancellationToken cancellationToken = default)
    {
        Agent target;

        try
        {
            target = await _targetResolver.ResolveTargetAsync(ownerUserId, input.TargetAgentId);
        }
        catch (UserFriendlyException ex)
        {
            return new AutomationStepDispatchResult
            {
                Status = AutomationStepDispatchStatus.Failed,
                ErrorMessage = ex.Message
            };
        }

        var connectionId = _connectionManager.GetConnectionId(target.Id);

        if (connectionId == null)
        {
            return AutomationStepDispatchResult.TargetOffline();
        }

        var timeout = TimeSpan.FromSeconds(Math.Clamp(input.TimeoutSeconds, 1, AgentDelegationLimits.MaxTimeoutSeconds));

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            var result = await _hubContext.Clients.Client(connectionId)
                .InvokeAsync<AgentStepDispatchResultDto>("ExecuteStep", input, timeoutSource.Token);

            return result == null
                ? new AutomationStepDispatchResult
                {
                    Status = AutomationStepDispatchStatus.Failed,
                    ErrorMessage = _localizer["ExecuteStepEmptyResponse", target.Name]
                }
                : AutomationStepDispatchResult.FromStepResult(result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            await CancelAsync(target.Id, [input.RunId], CancellationToken.None);

            return new AutomationStepDispatchResult
            {
                Status = AutomationStepDispatchStatus.Failed,
                ErrorMessage = _localizer["ExecuteStepTimedOut", target.Name, timeout.TotalSeconds]
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Dispatching automation step {StepRunId} to agent {AgentId} failed", input.RunId, target.Id);

            return AutomationStepDispatchResult.FromError(ex);
        }
    }

    public async Task CancelAsync(
        Guid targetAgentId,
        IReadOnlyCollection<Guid> agentRunIds,
        CancellationToken cancellationToken = default)
    {
        var connectionId = _connectionManager.GetConnectionId(targetAgentId);

        if (connectionId == null)
        {
            return;
        }

        foreach (var agentRunId in agentRunIds.Distinct())
        {
            try
            {
                await _hubContext.Clients.Client(connectionId)
                    .SendAsync("CancelAgentRuns", (Guid?) agentRunId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Cancelling agent run {AgentRunId} on agent {AgentId} failed", agentRunId, targetAgentId);
            }
        }
    }
}