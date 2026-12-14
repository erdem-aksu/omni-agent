using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class DefaultAgentWebChatPlugin : BaseAgentPlugin, IAgentWebChatPlugin, IAgentEventSourcePlugin
{
    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public Task<string> SendMessageAsync(string sessionId, string message)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendTypingIndicatorAsync(string sessionId)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendImageResponseAsync(string sessionId, string imageUrl)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendImageGenerationStatusAsync(string sessionId, string status)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendStreamChunkAsync(string sessionId, string chunk)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendStreamEndAsync(string sessionId)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendToolActivityAsync(string sessionId, string toolCallId, string payloadJson)
    {
        throw new NotImplementedException();
    }

    public Task<IReadOnlyList<string>> GetSeededHistoryAsync(string sessionId) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(SendMessageAsync, "SendMessage", "Send a message to a chat session"),
            Kernel.CreateFunctionFromMethod(SendTypingIndicatorAsync, "SendTypingIndicator", "Send a typing indicator to a user session"),
            Kernel.CreateFunctionFromMethod(SendImageResponseAsync, "SendImageResponse", "Send an image response to a chat session"),
            Kernel.CreateFunctionFromMethod(SendImageGenerationStatusAsync, "SendImageGenerationStatus", "Send image generation status to a chat session"),
            Kernel.CreateFunctionFromMethod(SendStreamChunkAsync, "SendStreamChunk", "Send one chunk of a streaming reply to a chat session"),
            Kernel.CreateFunctionFromMethod(SendStreamEndAsync, "SendStreamEnd", "Finish a streaming reply to a chat session")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}