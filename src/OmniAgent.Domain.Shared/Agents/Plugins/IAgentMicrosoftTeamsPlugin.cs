using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentMicrosoftTeamsPlugin : IAgentPlugin
{
    string AppId { get; }

    string AppPassword { get; }

    string TenantId { get; }

    Task SendMessageAsync(string channelId, string text);

    Task SendImageAsync(string channelId, byte[] imageData, string fileName);
}