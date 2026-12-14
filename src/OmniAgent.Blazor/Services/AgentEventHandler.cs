using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using OmniAgent.Agents;
using OmniAgent.Blazor.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus;

namespace OmniAgent.Blazor.Services;

public class AgentEventHandler : ILocalEventHandler<AutomationManualTriggerEventData>, ITransientDependency
{
    private IHubContext<AgentHub> HubContext { get; }
    private AgentConnectionManager ConnectionManager { get; }

    public AgentEventHandler(IHubContext<AgentHub> hubContext, AgentConnectionManager connectionManager)
    {
        HubContext = hubContext;
        ConnectionManager = connectionManager;
    }

    public async Task HandleEventAsync(AutomationManualTriggerEventData eventData)
    {
        var connectionId = ConnectionManager.GetConnectionId(eventData.AgentId);
        if (connectionId != null)
        {
            await HubContext.Clients.Client(connectionId).SendAsync("ProcessManualAutomation", eventData.AutomationId, eventData.Parameters);
        }
    }
}