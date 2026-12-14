using System.Net.Http;
using Microsoft.SemanticKernel;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public interface IAgentLanguageModelConfigurer : ITransientDependency
{
    string ProviderId { get; }

    bool SupportsFunctionCalling => true;

    bool SupportsStreaming => true;

    PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient);
}