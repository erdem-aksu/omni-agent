using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableConcurrentExecutionByStateWithRetry(
    5 * 60,
    AgentJobArgsBase.LockResource,
    IsSharedResource = true,
    MaxRetryAttempts = 5
)]
public interface IAgentUpdateJob : IAsyncBackgroundJob<AgentUpdateJobArgs>;