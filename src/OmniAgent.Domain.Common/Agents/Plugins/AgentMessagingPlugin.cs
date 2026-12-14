using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentMessagingPlugin : BaseAgentPlugin, IAgentMessagingPlugin, IAgentEventSourcePlugin
{
    private IAgentHubBridge? _hubBridge;

    public Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        _hubBridge = eventPublisher as IAgentHubBridge;

        return Task.CompletedTask;
    }

    public Task StopListeningAsync(CancellationToken cancellationToken)
    {
        _hubBridge = null;

        return Task.CompletedTask;
    }

    public async Task<string> ListAgentsAsync()
    {
        if (_hubBridge == null)
        {
            return "Error: AgentMessaging hub bridge is not available. The agent event listeners are not running.";
        }

        try
        {
            var sessionId = ChatExecutionContext.Current?.SessionId ?? string.Empty;

            return await _hubBridge.InvokeAsync("ExecuteChatQuery", "ListAgents", sessionId, "{}");
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public Task<string> DelegateTaskAsync(string targetAgentReference, string task, string? contextJson = null, int timeoutSeconds = 120) =>
        SendTaskAsync(targetAgentReference, task, contextJson, waitForResponse: false, timeoutSeconds, "AgentTaskReceived");

    public Task<string> AskAgentAsync(string targetAgentReference, string question, string? contextJson = null, int timeoutSeconds = 120) =>
        SendTaskAsync(targetAgentReference, question, contextJson, waitForResponse: true, timeoutSeconds, "AgentTaskReceived");

    public Task<string> SendMessageToAgentAsync(string targetAgentReference, string message, string? contextJson = null) =>
        SendTaskAsync(targetAgentReference, message, contextJson, waitForResponse: false, timeoutSeconds: 120, "AgentMessageReceived");

    private async Task<string> SendTaskAsync(
        string targetAgentReference,
        string taskText,
        string? contextJson,
        bool waitForResponse,
        int timeoutSeconds,
        string eventName)
    {
        if (_hubBridge == null)
        {
            return "Error: AgentMessaging hub bridge is not available. The agent event listeners are not running.";
        }

        if (string.IsNullOrWhiteSpace(targetAgentReference) || string.IsNullOrWhiteSpace(taskText))
        {
            return "Error: targetAgentReference and task are required. Call ListAgents first to resolve a real agent.";
        }

        try
        {
            var current = ChatExecutionContext.Current;
            var sessionId = current?.SessionId ?? string.Empty;
            var parentTaskId = current?.ParentTaskId?.ToString() ?? string.Empty;
            var correlationId = current?.CorrelationId.ToString() ?? Guid.NewGuid().ToString();
            var depth = (current?.Depth ?? 0) + 1;

            return await _hubBridge.InvokeAsync(
                "DelegateAgentTask",
                sessionId,
                targetAgentReference,
                taskText,
                contextJson ?? "{}",
                waitForResponse,
                timeoutSeconds,
                parentTaskId,
                correlationId,
                depth,
                eventName);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(ListAgentsAsync, "ListAgents", "Lists agents owned by the current user with live status/activity and enabled plugins. Call this before delegating so you use a real agent name or GUID; never guess."),
            Kernel.CreateFunctionFromMethod(DelegateTaskAsync, "DelegateTask", "Delegates a task to another agent asynchronously and returns a task id. The target agent must have an enabled EventTriggered automation for event 'AgentTaskReceived'. If the target is offline the task is queued. When it completes, the result is delivered back into this chat (if linked to a session)."),
            Kernel.CreateFunctionFromMethod(AskAgentAsync, "AskAgent", "Sends a question/task to another agent and waits for its result (timeout in seconds, max 600). The target agent must have an enabled EventTriggered automation for event 'AgentTaskReceived'. Use for synchronous agent-to-agent requests."),
            Kernel.CreateFunctionFromMethod(SendMessageToAgentAsync, "SendMessageToAgent", "Fire-and-forget message to another agent. The target agent must have an enabled EventTriggered automation for event 'AgentMessageReceived'.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}