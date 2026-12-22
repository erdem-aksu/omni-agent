using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Chats;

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

    Task<IReadOnlyList<ChatHistoryEntry>> GetSeededHistoryAsync(string sessionId);

    void AddToSeededHistory(string sessionId, string message, string reply);

    Task SaveHistorySummaryAsync(string sessionId, string summary, Guid lastMessageId);
}