using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableConcurrentExecutionByStateWithRetry(5 * 60, $"{{{nameof(AgentUpdateJobArgs.Id)}}}", MaxRetryAttempts = 5)]
public interface IAgentUpdateJob : IAsyncBackgroundJob<AgentUpdateJobArgs>;