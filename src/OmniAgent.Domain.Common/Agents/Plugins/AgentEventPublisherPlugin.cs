using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins;

public class AgentEventPublisherPlugin : BaseAgentPlugin, IAgentEventPublisherPlugin, IAgentEventSourcePlugin
{
    private IAgentEventPublisher? EventPublisher { get; set; }
    private CancellationToken CancellationToken { get; set; } = CancellationToken.None;

    private Lazy<List<string>>? _restrictedEventsLazy;

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);

        _restrictedEventsLazy = new Lazy<List<string>>(
            () =>
            {
                var restrictedEvents = new List<string>();
                if (Kernel.Data.TryGetValue("Plugins", out var pluginsObj) && pluginsObj is List<IAgentKernelPlugin> plugins)
                {
                    restrictedEvents = plugins.SelectMany(p => p.Definition.EventDefinitions.Select(d => d.Name)).Distinct().ToList();
                }

                return restrictedEvents;
            }
        );
    }

    private List<string> RestrictedEvents => _restrictedEventsLazy!.Value;

    public async Task PublishEventAsync(string eventName, Dictionary<string, string?> eventData)
    {
        Check.NotNull(EventPublisher, nameof(EventPublisher));

        if (RestrictedEvents.Contains(eventName))
        {
            throw new InvalidOperationException($"Publishing to known event '{eventName}' is restricted.");
        }

        await EventPublisher.PublishEventAsync(eventName, eventData, CancellationToken);
    }

    public async Task<List<Dictionary<string, object?>>> PublishEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData)
    {
        Check.NotNull(EventPublisher, nameof(EventPublisher));

        if (RestrictedEvents.Contains(eventName))
        {
            throw new InvalidOperationException($"Publishing to known event '{eventName}' is restricted.");
        }

        return await EventPublisher.PublishEventWithResponseAsync(eventName, eventData, CancellationToken);
    }

    public async Task PublishAgentEventAsync(string eventName, Dictionary<string, string?> eventData)
    {
        Check.NotNull(EventPublisher, nameof(EventPublisher));

        if (RestrictedEvents.Contains(eventName))
        {
            throw new InvalidOperationException($"Publishing to known event '{eventName}' is restricted.");
        }

        await EventPublisher.PublishAgentEventAsync(eventName, eventData, CancellationToken);
    }

    public async Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData)
    {
        Check.NotNull(EventPublisher, nameof(EventPublisher));

        if (RestrictedEvents.Contains(eventName))
        {
            throw new InvalidOperationException($"Publishing to known event '{eventName}' is restricted.");
        }

        return await EventPublisher.PublishAgentEventWithResponseAsync(eventName, eventData, CancellationToken);
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(PublishEventAsync, "PublishEvent", "Publishes a custom event to the SignalR hub"),
            Kernel.CreateFunctionFromMethod(PublishEventWithResponseAsync, "PublishEventWithResponse", "Publishes a custom event to the SignalR hub and waits for a response"),
            Kernel.CreateFunctionFromMethod(PublishAgentEventAsync, "PublishAgentEvent", "Publishes a custom event to the SignalR hub for other agents in the same user account"),
            Kernel.CreateFunctionFromMethod(PublishAgentEventWithResponseAsync, "PublishAgentEventWithResponse", "Publishes a custom event to the SignalR hub for other agents in the same user account and waits for responses")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    public Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        EventPublisher = eventPublisher;
        CancellationToken = cancellationToken;
        return Task.CompletedTask;
    }

    public Task StopListeningAsync(CancellationToken cancellationToken)
    {
        EventPublisher = null;
        return Task.CompletedTask;
    }
}