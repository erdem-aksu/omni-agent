using System;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationRunCanceller
{
    Task CancelByAgentRunAsync(Guid agentRunId, CancellationToken cancellationToken = default);

    Task CancelRunAsync(Guid automationRunId, CancellationToken cancellationToken = default);

    Task CancelChatSessionRunsAsync(Guid chatSessionId, Guid agentId, CancellationToken cancellationToken = default);

    Task CancelAgentChatRunsAsync(Guid agentId, CancellationToken cancellationToken = default);
}