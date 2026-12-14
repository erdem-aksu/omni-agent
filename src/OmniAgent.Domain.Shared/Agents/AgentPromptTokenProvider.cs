using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentPromptTokenProvider : IAgentPromptTokenProvider, ISingletonDependency
{
    public string[] GetListOfAllowedTokensForAutomation() =>
    [
        "Agent.Name",
        "Agent.Description",
        "Automation.Name",
        "Automation.Description",
        "EventName",
        "EventData.{Key}",
        "StepResults.Step{order}.Success",
        "StepResults.Step{order}.Result",
        "StepResults.Step{order}.ErrorMessage",
        "StepResults.Step{order}.Duration",
        "UserContext.{Key}"
    ];
}