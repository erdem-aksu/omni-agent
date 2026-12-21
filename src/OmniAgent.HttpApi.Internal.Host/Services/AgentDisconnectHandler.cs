using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;

namespace OmniAgent.Services;

/// <summary>
/// Closes what a lost agent left open, unless it reconnects within the grace period.
/// </summary>
public class AgentDisconnectHandler : ISingletonDependency
{
    private static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(15);

    private readonly AgentConnectionManager _connectionManager;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<AgentDisconnectHandler> _logger;

    public AgentDisconnectHandler(
        AgentConnectionManager connectionManager,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<AgentDisconnectHandler> logger)
    {
        _connectionManager = connectionManager;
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
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clean up after agent {AgentId} disconnected", agentId);
        }
    }
}