using OmniAgent.BackgroundJobs;

namespace OmniAgent.Agents.Jobs;

[DisableMultipleQueuedItems(60 * 60)]
[DisableConcurrentExecutionByState(60 * 60)]
public interface IAutomationRunCleanUpJob : IAsyncBackgroundJob;