using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentEventSourcePlugin : IAgentPlugin
{
    Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken);

    Task StopListeningAsync(CancellationToken cancellationToken);
}