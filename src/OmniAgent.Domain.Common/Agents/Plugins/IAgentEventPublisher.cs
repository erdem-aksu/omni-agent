using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentEventPublisher
{
    Task PublishEventAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default);

    Task<List<Dictionary<string, object?>>> PublishEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default);

    Task PublishAgentEventAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default);

    Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponseAsync(string eventName, Dictionary<string, string?> eventData, CancellationToken cancellationToken = default);
}