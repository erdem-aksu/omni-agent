using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableConcurrentExecutionByStateWithRetry(5 * 60, $"{{{nameof(AgentCreateJobArgs.Id)}}}", MaxRetryAttempts = 5)]
public interface IAgentCreateJob : IAsyncBackgroundJob<AgentCreateJobArgs>;