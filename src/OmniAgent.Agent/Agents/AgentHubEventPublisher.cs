using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public class AgentHubEventPublisher : IAgentEventPublisher, IAgentHubBridge
{
    private readonly HubConnection _hubConnection;

    public AgentHubEventPublisher(HubConnection hubConnection)
    {
        _hubConnection = hubConnection;
    }

    public HubConnection GetHubConnection() => _hubConnection;

    public async Task PublishEventAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default)
    {
        await _hubConnection.SendAsync("SendEventTriggeredAutomations", eventName, eventData, cancellationToken);
    }

    public async Task<List<Dictionary<string, object?>>> PublishEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default)
    {
        return await _hubConnection.InvokeAsync<List<Dictionary<string, object?>>>("SendEventTriggeredAutomationsWithResponse", eventName, eventData, cancellationToken);
    }

    public async Task PublishAgentEventAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default)
    {
        await _hubConnection.SendAsync("PublishAgentEvent", eventName, eventData, cancellationToken);
    }

    public async Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default)
    {
        return await _hubConnection.InvokeAsync<List<Dictionary<string, object?>>>("PublishAgentEventWithResponse", eventName, eventData, cancellationToken);
    }

    public async Task<string> InvokeAsync(string method, params object?[] arguments) =>
        await _hubConnection.InvokeCoreAsync<string>(method, arguments);
}