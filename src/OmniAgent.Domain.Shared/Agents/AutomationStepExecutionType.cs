namespace OmniAgent.Agents;

public enum AutomationStepExecutionType
{
    Direct = 0,
    AIAssisted = 1,
    Escalation = 2,
    HumanInput = 3,
    DelegateToAgent = 4,
    Wait = 5
}