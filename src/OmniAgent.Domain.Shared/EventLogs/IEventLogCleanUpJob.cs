using OmniAgent.BackgroundJobs;

namespace OmniAgent.EventLogs;

[DisableMultipleQueuedItems(60 * 60)]
[DisableConcurrentExecutionByState(60 * 60)]
public interface IEventLogCleanUpJob : IAsyncBackgroundJob;