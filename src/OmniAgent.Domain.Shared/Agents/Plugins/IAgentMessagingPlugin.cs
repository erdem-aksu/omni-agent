using System;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentMessagingPlugin : IAgentPlugin
{
    Task<string> ListAgentsAsync();

    Task<string> DelegateTaskAsync(string targetAgentReference, string task, string? contextJson = null, int timeoutSeconds = 120);

    Task<string> AskAgentAsync(string targetAgentReference, string question, string? contextJson = null, int timeoutSeconds = 120);

    Task<string> SendMessageToAgentAsync(string targetAgentReference, string message, string? contextJson = null);

    Task<AutomationDelegationResult> DelegateAutomationStepAsync(
        Guid targetAgentId,
        string taskText,
        int depth,
        int timeoutSeconds,
        Guid? parentRunId = null,
        CancellationToken cancellationToken = default);
}