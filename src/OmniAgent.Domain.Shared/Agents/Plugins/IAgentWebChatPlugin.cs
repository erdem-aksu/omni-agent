using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentWebChatPlugin : IAgentPlugin
{
    Task<string> SendMessageAsync(string sessionId, string message);

    Task<string> SendTypingIndicatorAsync(string sessionId);

    Task<string> SendImageResponseAsync(string sessionId, string imageUrl);

    Task<string> SendImageGenerationStatusAsync(string sessionId, string status);

    Task<string> SendStreamChunkAsync(string sessionId, string chunk);

    Task<string> SendStreamEndAsync(string sessionId);

    Task<string> SendToolActivityAsync(string sessionId, string toolCallId, string payloadJson);

    Task<IReadOnlyList<string>> GetSeededHistoryAsync(string sessionId);
}