using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentEventPublisherPlugin : IAgentPlugin
{
    Task PublishEventAsync(string eventName, Dictionary<string, string?> eventData);

    Task<List<Dictionary<string, object?>>> PublishEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData);

    Task PublishAgentEventAsync(string eventName, Dictionary<string, string?> eventData);

    Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData);
}