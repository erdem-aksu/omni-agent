using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

public class AgentEventHandler :
    IDistributedEventHandler<AutomationManualTriggerEventData>,
    IDistributedEventHandler<AgentRunCancelEventData>,
    IDistributedEventHandler<AutomationRerunEventData>,
    IDistributedEventHandler<AutomationResumeEventData>,
    ITransientDependency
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

    public Task HandleEventAsync(AutomationManualTriggerEventData eventData) =>
        SendAsync(eventData.AgentId, "ProcessManualAutomation", eventData.AutomationId, eventData.Parameters);

    public async Task HandleEventAsync(AgentRunCancelEventData eventData)
    {
        if (eventData.RunId is { } runId)
        {
            await AutomationRunCanceller.CancelByAgentRunAsync(runId);
        }

        await SendAsync(eventData.AgentId, "CancelAgentRuns", eventData.RunId);
    }

    public Task HandleEventAsync(AutomationRerunEventData eventData) =>
        SendAsync(
            eventData.AgentId,
            "RerunAutomation",
            eventData.AutomationId,
            eventData.TriggerEventName,
            eventData.EventData,
            eventData.Parameters
        );

    public Task HandleEventAsync(AutomationResumeEventData eventData) =>
        SendAsync(
            eventData.AgentId,
            "ResumeAutomation",
            eventData.AutomationId,
            eventData.TriggerEventName,
            eventData.EventData,
            eventData.Parameters,
            eventData.ParentRunId,
            eventData.Steps
        );

    private async Task SendAsync(Guid agentId, string method, params object?[] arguments)
    {
        var connectionId = ConnectionManager.GetConnectionId(agentId);
        if (connectionId != null)
        {
            await HubContext.Clients.Client(connectionId).SendCoreAsync(method, arguments);
        }
    }
}