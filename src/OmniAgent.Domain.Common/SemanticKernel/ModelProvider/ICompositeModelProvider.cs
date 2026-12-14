using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;

namespace OmniAgent.SemanticKernel.ModelProvider;

public interface ICompositeModelProvider
{
    Task<IDictionary<AgentModelType, List<ModelInfo>>> GetAvailableModelsAsync(
        string? providerType,
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default);
}