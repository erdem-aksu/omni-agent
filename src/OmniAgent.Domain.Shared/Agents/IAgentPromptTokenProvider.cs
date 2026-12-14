namespace OmniAgent.Agents;

public interface IAgentPromptTokenProvider
{
    string[] GetListOfAllowedTokensForAutomation();
}