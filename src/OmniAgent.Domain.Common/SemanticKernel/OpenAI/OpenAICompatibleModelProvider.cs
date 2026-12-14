using OmniAgent.Agents;

namespace OmniAgent.SemanticKernel.OpenAI;

public class OpenAICompatibleModelProvider : OpenAIModelProvider
{
    public override string ProviderId => AgentModelProtocolIds.OpenAICompatibleProviderId;
}