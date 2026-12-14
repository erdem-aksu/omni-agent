using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableConcurrentExecutionByStateWithRetry(5 * 60, $"{{{nameof(AgentDeleteJobArgs.Id)}}}", MaxRetryAttempts = 5)]
public interface IAgentDeleteJob : IAsyncBackgroundJob<AgentDeleteJobArgs>;