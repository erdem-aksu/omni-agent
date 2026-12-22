namespace OmniAgent.Agents;

public static class AutomationRunLimits
{
    public const int DefaultTimeoutSeconds = 3600;

    public const int DispatchedLeaseGraceSeconds = 60;

    public const int BusyRetryDelaySeconds = 2;

    public const int DispatchBatchSize = 100;

    public const int SchedulerBatchSize = 500;

    public const int SchedulerTickBudgetSeconds = 20;

    public const int DefaultAgentCapacity = 5;

    public const int MaxErrorLength = 2000;

    public const int MaxResultLength = 100_000;

    public const int MaxTriggerEntries = 50;

    public const int MaxTriggerValueLength = 4000;

    public static readonly int[] OfflineRetryDelaysSeconds = [5, 10, 30, 60];

    public static readonly int[] ResultRetryDelaysSeconds = [1, 5, 15, 30];
}