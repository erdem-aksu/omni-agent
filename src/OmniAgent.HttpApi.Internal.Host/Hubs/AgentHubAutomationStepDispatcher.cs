using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Localization;
using OmniAgent.Services;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Hubs;

public class AgentHubAutomationStepDispatcher : IAutomationStepDispatcher, ITransientDependency
{
    private readonly IHubContext<AgentHub> _hubContext;
    private readonly AgentConnectionManager _connectionManager;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentChatService _chatService;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly ILogger<AgentHubAutomationStepDispatcher> _logger;

    public AgentHubAutomationStepDispatcher(
        IHubContext<AgentHub> hubContext,
        AgentConnectionManager connectionManager,
        IAutomationTargetAccessChecker targetAccessChecker,
        IRepository<Agent, Guid> agentRepository,
        AgentChatService chatService,
        IStringLocalizer<OmniAgentResource> localizer,
        ILogger<AgentHubAutomationStepDispatcher> logger)
    {
        _hubContext = hubContext;
        _connectionManager = connectionManager;
        _targetAccessChecker = targetAccessChecker;
        _agentRepository = agentRepository;
        _chatService = chatService;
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
            target = await _agentRepository.GetAsync(input.TargetAgentId);
            await _targetAccessChecker.CheckAsync(ownerUserId, [target.Id]);
        }
        catch (Exception ex) when (ex is UserFriendlyException or EntityNotFoundException)
        {
            return new AutomationStepDispatchResult
            {
                Status = AutomationStepDispatchStatus.Failed,
                ErrorMessage = ex is UserFriendlyException ? ex.Message : _localizer["DelegateTargetNotFound", input.TargetAgentId]
            };
        }

        var connectionId = _connectionManager.GetConnectionId(target.Id);

        if (connectionId == null)
        {
            return AutomationStepDispatchResult.TargetOffline();
        }

        if (input.ChatSessionId is not { } chatSessionId)
        {
            return await ExecuteStepAsync(target, connectionId, input, cancellationToken);
        }

        await _chatService.ReportChatActivityAsync(
            target.Id,
            chatSessionId,
            AgentActivityState.Chatting,
            input.TriggerEventData.GetValueOrDefault("MessageText")
        );

        var result = await ExecuteStepAsync(target, connectionId, input, cancellationToken);

        // A busy or lost agent gets the step again, so the chat is still waiting for its reply.
        if (result.Status is not (AutomationStepDispatchStatus.Busy or AutomationStepDispatchStatus.TargetOffline))
        {
            await _chatService.ReportChatActivityAsync(target.Id, chatSessionId, AgentActivityState.Idle);
        }

        return result;
    }

    private async Task<AutomationStepDispatchResult> ExecuteStepAsync(
        Agent target,
        string connectionId,
        AgentStepDispatchDto input,
        CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromSeconds(Math.Clamp(input.TimeoutSeconds, 1, AgentRunLimits.MaxStepTimeoutSeconds));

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
        catch (Exception ex) when (ex is IOException || cancellationToken.IsCancellationRequested)
        {
            // The agent may still be running the step. It is delivered again with the same run id, so
            // the agent returns the result of the running step instead of starting it twice.
            _logger.LogWarning(ex, "Lost the connection to agent {AgentId} while it was running automation step {StepRunId}", target.Id, input.RunId);

            return AutomationStepDispatchResult.TargetOffline();
        }
        catch (Exception ex)
        {
            await CancelAsync(target.Id, [input.RunId], CancellationToken.None);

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