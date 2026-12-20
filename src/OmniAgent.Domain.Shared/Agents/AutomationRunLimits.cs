namespace OmniAgent.Agents;

public static class AutomationRunLimits
{
    public const int MaxOutputSummaryLength = 2000;

    public const int MaxArgumentsSummaryLength = 500;

    public const int MaxResultSummaryLength = 500;

    public const int MaxErrorLength = 2000;

    public const int MaxNameLength = 256;

    public const int MaxSteps = 100;

    public const int MaxStepIterations = 100;

    public const int MaxLoopIterations = 100;

    public const int MaxStepConcurrency = 20;

    public const int MaxToolCallsPerRun = 500;

    public const int MaxRememberedToolCalls = 500;

    public const int MaxTriggerEntries = 50;

    public const int MaxTriggerValueLength = 4000;

    public const int DefaultMaxModelRequestsPerStep = 25;

    public const int MaxModelRequestsPerStepLimit = 200;

    public const int MaxConsecutiveFailuresLimit = 1000;

    public const int MaxStepTimeoutSeconds = 3600;
}