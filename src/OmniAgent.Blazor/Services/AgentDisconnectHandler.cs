using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Blazor.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;

namespace OmniAgent.Blazor.Services;

/// <summary>
/// Closes what a lost agent left open, unless it reconnects within the grace period.
/// </summary>
public class AgentDisconnectHandler : ISingletonDependency
{
    private static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(15);

    private readonly AgentConnectionManager _connectionManager;
    private readonly AgentActivityRegistry _activityRegistry;
    private readonly ChatService _chatService;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<AgentDisconnectHandler> _logger;

    public AgentDisconnectHandler(
        AgentConnectionManager connectionManager,
        AgentActivityRegistry activityRegistry,
        ChatService chatService,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<AgentDisconnectHandler> logger)
    {
        _connectionManager = connectionManager;
        _activityRegistry = activityRegistry;
        _chatService = chatService;
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    public void Schedule(Guid agentId) => _ = HandleAsync(agentId);

    private async Task HandleAsync(Guid agentId)
    {
        try
        {
            await Task.Delay(GracePeriod);

            if (_connectionManager.GetConnectionId(agentId) != null)
            {
                return;
            }

            using var scope = _serviceScopeFactory.CreateScope();
            var unitOfWorkManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();

            using var unitOfWork = unitOfWorkManager.Begin();
            await scope.ServiceProvider.GetRequiredService<ApprovalDecisionManager>().ExpirePendingForAgentAsync(agentId);
            await unitOfWork.CompleteAsync();

            _activityRegistry.Remove(agentId);
            _chatService.NotifyAgentDisconnected(agentId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clean up after agent {AgentId} disconnected", agentId);
        }
    }
}