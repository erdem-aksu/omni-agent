using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentChatHistoryPlugin : IAgentPlugin
{
    Task<List<string>> GetChatHistoryAsync(string conversationId);

    Task AddMessageAsync(string conversationId, string message);

    Task ClearHistoryAsync(string conversationId);
}