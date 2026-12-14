using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentChatHistoryPlugin : BaseAgentPlugin, IAgentChatHistoryPlugin
{
    private IMemoryCache MemoryCache => LazyServiceProvider.LazyGetRequiredService<IMemoryCache>();

    private readonly TimeSpan _retentionTime = TimeSpan.FromHours(1);

    public Task<List<string>> GetChatHistoryAsync(string conversationId)
    {
        var history = MemoryCache.Get<List<string>>($"ChatHistory_{conversationId}") ?? [];

        return Task.FromResult(history);
    }

    public async Task AddMessageAsync(string conversationId, string message)
    {
        var chatHistory = await GetChatHistoryAsync(conversationId);
        chatHistory.Add(message);

        while (chatHistory.Count > 50)
        {
            chatHistory.RemoveAt(0);
        }

        MemoryCache.Set($"ChatHistory_{conversationId}", chatHistory, _retentionTime);
    }

    public Task ClearHistoryAsync(string conversationId)
    {
        MemoryCache.Remove($"ChatHistory_{conversationId}");

        return Task.CompletedTask;
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GetChatHistoryAsync, "GetChatHistory", "Get the chat history for a specific conversation"),
            Kernel.CreateFunctionFromMethod(AddMessageAsync, "AddMessageToHistory", "Add a message to the chat history for a specific conversation"),
            Kernel.CreateFunctionFromMethod(ClearHistoryAsync, "ClearChatHistory", "Clear the chat history for a specific conversation")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}