using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

public class AgentEventHandler : IDistributedEventHandler<AgentRunCancelEventData>, ITransientDependency
{
    private IHubContext<AgentHub> HubContext { get; }
    private AgentConnectionManager ConnectionManager { get; }
    private IAutomationRunCanceller AutomationRunCanceller { get; }

    public AgentEventHandler(
        IHubContext<AgentHub> hubContext,
        AgentConnectionManager connectionManager,
        IAutomationRunCanceller automationRunCanceller)
    {
        HubContext = hubContext;
        ConnectionManager = connectionManager;
        AutomationRunCanceller = automationRunCanceller;
    }

    public async Task HandleEventAsync(AgentRunCancelEventData eventData)
    {
        if (eventData.RunId is { } runId)
        {
            await AutomationRunCanceller.CancelByAgentRunAsync(runId);
        }

        var connectionId = ConnectionManager.GetConnectionId(eventData.AgentId);
        if (connectionId != null)
        {
            await HubContext.Clients.Client(connectionId).SendCoreAsync("CancelAgentRuns", [eventData.RunId]);
        }
    }
}