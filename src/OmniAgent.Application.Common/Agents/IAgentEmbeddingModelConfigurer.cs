using System.Net.Http;
using Microsoft.SemanticKernel;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public interface IAgentEmbeddingModelConfigurer : ITransientDependency
{
    string ProviderId { get; }

    void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient);
}