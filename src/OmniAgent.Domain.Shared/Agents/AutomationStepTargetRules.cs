namespace OmniAgent.Agents;

public static class AutomationStepTargetRules
{
    // Wait, human input and loop markers are pure orchestration and run without an agent worker.
    public static bool IsControlStep(AutomationStepExecutionType executionType, int? loopEndOrder) =>
        executionType is AutomationStepExecutionType.Wait or AutomationStepExecutionType.HumanInput
        || loopEndOrder.HasValue;

    public static bool RequiresTargetAgent(AutomationStepExecutionType executionType, int? loopEndOrder) =>
        !IsControlStep(executionType, loopEndOrder);
}