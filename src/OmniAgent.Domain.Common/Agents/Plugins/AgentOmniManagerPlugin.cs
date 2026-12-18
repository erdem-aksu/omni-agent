using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentOmniManagerPlugin : BaseAgentPlugin, IAgentOmniManagerPlugin, IAgentEventSourcePlugin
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

    public Task<string> ListAgentsAsync() =>
        ExecuteQueryAsync("ListAgents", "{}");

    public Task<string> GetAgentStatusAsync(string agentReference) =>
        ExecuteQueryAsync("GetAgent", JsonSerializer.Serialize(new { agentReference }));

    public Task<string> ListAutomationsAsync(string? agentReference = null) =>
        ExecuteQueryAsync("ListAutomations", JsonSerializer.Serialize(new { agentReference }));

    public Task<string> GetRecentAgentLogsAsync(string agentReference, int take = 10, bool onlyErrors = false) =>
        ExecuteQueryAsync("RecentLogs", JsonSerializer.Serialize(new { agentReference, take, onlyErrors }));

    public Task<string> ListModelProvidersAsync() =>
        ExecuteQueryAsync("ListModelProviders", "{}");

    public async Task<string> ProposeActionAsync(string actionType, string title, string parametersJson)
    {
        if (_hubBridge == null)
        {
            return "Error: OmniManager hub bridge is not available. The agent event listeners are not running.";
        }

        var sessionId = ChatExecutionContext.Current?.SessionId ?? string.Empty;

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return "Error: Actions can only be proposed from a chat session. Tell the user to use the chat panel.";
        }

        try
        {
            return await _hubBridge.InvokeAsync("ProposeChatAction", sessionId, actionType, title, parametersJson);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    private async Task<string> ExecuteQueryAsync(string operation, string payloadJson)
    {
        if (_hubBridge == null)
        {
            return "Error: OmniManager hub bridge is not available. The agent event listeners are not running.";
        }

        try
        {
            var sessionId = ChatExecutionContext.Current?.SessionId ?? string.Empty;

            return await _hubBridge.InvokeAsync("ExecuteChatQuery", operation, sessionId, payloadJson);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<Microsoft.SemanticKernel.KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(ListAgentsAsync, "ListAgents", "Lists all agents owned by the current user with their status, model, enabled plugins, automation counts and live activity. Always call this before referencing or acting on an agent so you use real names and GUIDs; never guess them."),
            Kernel.CreateFunctionFromMethod(GetAgentStatusAsync, "GetAgentStatus", "Gets the status, live activity, last log and automation summary for one agent by exact name, partial name or GUID (resolve it with ListAgents first)."),
            Kernel.CreateFunctionFromMethod(ListAutomationsAsync, "ListAutomations", "Lists automations (optionally for one agent) with type, active state, trigger event, schedule and last/next execution."),
            Kernel.CreateFunctionFromMethod(GetRecentAgentLogsAsync, "GetRecentAgentLogs", "Gets recent log entries for an agent. Set onlyErrors to true to focus on failures."),
            Kernel.CreateFunctionFromMethod(ListModelProvidersAsync, "ListModelProviders", "Lists available model providers (id, display name, modalities, function calling/streaming support). Use the id as providerId when proposing CreateAgent."),
            Kernel.CreateFunctionFromMethod(ProposeActionAsync, "ProposeAction", "Proposes a management action for the user to confirm with a card in chat. It does NOT execute anything. Action types: StartAgent {agentId}, StopAgent {agentId}, UpgradeAgent {agentId}, DeleteAgent {agentId}, TriggerManualAutomation {automationId, parameters:[{name,value}]}, SetAutomationActive {agentId, automationId, isActive}, SetPluginEnabled {agentId, pluginName, isEnabled}, CreateAutomation {agentId, name, description, automationType (Manual|Scheduled|EventTriggered|Api|FileWatcher), cron, triggerEventName, steps:[{order,name,description,action,executionType (Direct|AIAssisted),parameters:[{name,value}],dependencies}]}, CreateAgent {name, description, providerId, model, endpoint, chatSystemPrompt, plugins:[{pluginName,isEnabled,configuration}], automations:[...]}. Never include secrets (API keys, passwords, tokens) in parameters. After proposing, tell the user a confirmation card is waiting in chat and do not claim the action is done.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}