using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationStepDispatcher
{
    Task<AutomationStepDispatchResult> DispatchAsync(
        Guid ownerUserId,
        AgentStepDispatchDto input,
        CancellationToken cancellationToken = default);

    Task CancelAsync(
        Guid targetAgentId,
        IReadOnlyCollection<Guid> agentRunIds,
        CancellationToken cancellationToken = default);
}