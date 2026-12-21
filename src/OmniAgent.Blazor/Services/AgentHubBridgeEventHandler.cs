using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Blazor.Services;

/// <summary>
/// Receives what the agent host publishes and hands it to the user interface.
/// </summary>
public class AgentHubBridgeEventHandler :
    IDistributedEventHandler<AgentChatEventEto>,
    IDistributedEventHandler<AgentPresenceEto>,
    IDistributedEventHandler<AgentActivityChangedEto>,
    ITransientDependency
{
    private readonly ChatService _chatService;
    private readonly AgentActivityRegistry _activityRegistry;

    public AgentHubBridgeEventHandler(ChatService chatService, AgentActivityRegistry activityRegistry)
    {
        _chatService = chatService;
        _activityRegistry = activityRegistry;
    }

    public Task HandleEventAsync(AgentChatEventEto eventData) => _chatService.HandleAgentEventAsync(eventData);

    public Task HandleEventAsync(AgentPresenceEto eventData)
    {
        _chatService.HandlePresence(eventData);

        return Task.CompletedTask;
    }

    public Task HandleEventAsync(AgentActivityChangedEto eventData)
    {
        _activityRegistry.Report(eventData.Activity);

        return Task.CompletedTask;
    }
}