using System.Net.Http;
using Microsoft.SemanticKernel;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public interface IAgentAudioModelConfigurer : ITransientDependency
{
    string ProviderId { get; }

    PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient);
}