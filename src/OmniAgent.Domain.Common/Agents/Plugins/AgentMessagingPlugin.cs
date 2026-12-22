using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentMessagingPlugin : BaseAgentPlugin, IAgentMessagingPlugin, IAgentEventSourcePlugin
{
    private static readonly JsonSerializerOptions DelegationJsonOptions = new() { PropertyNameCaseInsensitive = true };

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

    [KernelFunction("ListAgents")]
    [Description("Lists agents owned by the current user with live status/activity and enabled plugins. Call this before delegating so you use a real agent name or GUID; never guess.")]
    public async Task<string> ListAgentsAsync()
    {
        if (_hubBridge == null)
        {
            return "Error: AgentMessaging hub bridge is not available. The agent event listeners are not running.";
        }

        try
        {
            return await _hubBridge.InvokeAsync(
                "ExecuteChatQuery",
                "ListAgents",
                ChatExecutionContext.CallerSessionId,
                "{}"
            );
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    [KernelFunction("DelegateTask")]
    [HasSideEffects]
    [Description("Delegates a task to another agent asynchronously and returns a task id. The target agent must have the AgentMessaging plugin enabled or an enabled EventTriggered automation for event 'AgentTaskReceived'. If the target is offline the task is queued. When it completes, the result is delivered back into this chat (if linked to a session).")]
    public Task<string> DelegateTaskAsync(string targetAgentReference, string task, string? contextJson = null, int timeoutSeconds = 120) =>
        SendTaskAsync(targetAgentReference, task, contextJson, waitForResponse: false, timeoutSeconds, "AgentTaskReceived");

    [KernelFunction("AskAgent")]
    [HasSideEffects]
    [Description("Sends a question/task to another agent and waits for its result (timeout in seconds, max 600). The target agent must have the AgentMessaging plugin enabled or an enabled EventTriggered automation for event 'AgentTaskReceived'. Use for synchronous agent-to-agent requests.")]
    public Task<string> AskAgentAsync(string targetAgentReference, string question, string? contextJson = null, int timeoutSeconds = 120) =>
        SendTaskAsync(targetAgentReference, question, contextJson, waitForResponse: true, timeoutSeconds, "AgentTaskReceived");

    [KernelFunction("SendMessageToAgent")]
    [HasSideEffects]
    [Description("Fire-and-forget message to another agent. The target agent must have the AgentMessaging plugin enabled or an enabled EventTriggered automation for event 'AgentMessageReceived'.")]
    public Task<string> SendMessageToAgentAsync(string targetAgentReference, string message, string? contextJson = null) =>
        SendTaskAsync(targetAgentReference, message, contextJson, waitForResponse: false, timeoutSeconds: 120, "AgentMessageReceived");

    public async Task<AutomationDelegationResult> DelegateAutomationStepAsync(
        Guid targetAgentId,
        string taskText,
        int depth,
        int timeoutSeconds,
        Guid? parentRunId = null,
        CancellationToken cancellationToken = default)
    {
        if (_hubBridge == null)
        {
            return new AutomationDelegationResult
            {
                ErrorMessage = "Error: AgentMessaging hub bridge is not available. The agent event listeners are not running."
            };
        }

        AutomationDelegationResult prepared;

        try
        {
            var preparedJson = await _hubBridge.InvokeAsync("PrepareAutomationDelegation", targetAgentId, depth, parentRunId);
            prepared = JsonSerializer.Deserialize<AutomationDelegationResult>(preparedJson, DelegationJsonOptions)
                       ?? new AutomationDelegationResult { ErrorMessage = "Error: The delegation preparation returned no result." };
            prepared.ErrorMessage ??= ReadError(preparedJson);
        }
        catch (Exception ex)
        {
            return new AutomationDelegationResult { ErrorMessage = $"Error: {ex.Message}" };
        }

        if (!prepared.Success || prepared.Runs.Count == 0)
        {
            return prepared;
        }

        try
        {
            var responseJson = await _hubBridge
                .InvokeAsync(
                    "DelegateAutomationStepTask",
                    targetAgentId,
                    taskText,
                    JsonSerializer.Serialize(prepared.Runs),
                    depth,
                    timeoutSeconds,
                    parentRunId
                )
                .WaitAsync(cancellationToken);

            var response = JsonSerializer.Deserialize<AutomationDelegationResult>(responseJson, DelegationJsonOptions)
                           ?? new AutomationDelegationResult { ErrorMessage = "Error: The delegation returned no result." };
            response.ErrorMessage ??= ReadError(responseJson);

            response.TargetAgentId = prepared.TargetAgentId;
            response.TargetAgentName ??= prepared.TargetAgentName;
            response.Runs = prepared.Runs;

            return response;
        }
        catch (OperationCanceledException)
        {
            await CancelAgentRunsAsync(targetAgentId, prepared.Runs);

            return new AutomationDelegationResult
            {
                Cancelled = true,
                ErrorMessage = "The delegation was cancelled.",
                TargetAgentId = prepared.TargetAgentId,
                TargetAgentName = prepared.TargetAgentName,
                Runs = prepared.Runs
            };
        }
        catch (Exception ex)
        {
            return new AutomationDelegationResult
            {
                ErrorMessage = $"Error: {ex.Message}",
                TargetAgentId = prepared.TargetAgentId,
                TargetAgentName = prepared.TargetAgentName,
                Runs = prepared.Runs
            };
        }
    }

    private async Task CancelAgentRunsAsync(Guid targetAgentId, List<AutomationDelegationRun> runs)
    {
        if (_hubBridge == null || runs.Count == 0)
        {
            return;
        }

        try
        {
            await _hubBridge.InvokeAsync("CancelAgentRuns", targetAgentId, JsonSerializer.Serialize(runs));
        }
        catch
        {
            // ignore
        }
    }

    private static string? ReadError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);

            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("error", out var error)
                ? error.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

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
            var parentTaskId = current?.ParentTaskId?.ToString() ?? string.Empty;
            var correlationId = current?.CorrelationId.ToString() ?? Guid.NewGuid().ToString();

            return await _hubBridge.InvokeAsync(
                "DelegateAgentTask",
                ChatExecutionContext.CallerSessionId,
                targetAgentReference,
                taskText,
                contextJson ?? "{}",
                waitForResponse,
                timeoutSeconds,
                parentTaskId,
                correlationId,
                eventName
            );
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}