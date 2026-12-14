using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.SemanticKernel.ModelProvider;

public interface IModelProvider
{
    string ProviderId { get; }

    Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default);
}