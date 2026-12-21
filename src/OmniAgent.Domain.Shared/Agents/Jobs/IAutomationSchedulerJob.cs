using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableConcurrentExecutionByState(5 * 60)]
public interface IAutomationSchedulerJob : IAsyncBackgroundJob;