using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.HuggingFace;

public class HuggingFaceModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.HuggingFace;
    public override Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            GetStaticModels(
                () =>
                [
                    new ModelInfo("deepseek-ai/DeepSeek-V3.2", "DeepSeek V3.2", AgentModelType.Text),
                    new ModelInfo("deepseek-ai/DeepSeek-V3.1", "DeepSeek V3.1", AgentModelType.Text),
                    new ModelInfo("deepseek-ai/DeepSeek-V3-0324", "DeepSeek V3 0324", AgentModelType.Text),

                    new ModelInfo("black-forest-labs/FLUX.1-dev", "Black Forest Labs FLUX.1 Dev", AgentModelType.Image),
                    new ModelInfo("black-forest-labs/FLUX.1-schnell", "Black Forest Labs FLUX.1 Schnell", AgentModelType.Image),
                    new ModelInfo("stabilityai/stable-diffusion-xl-base-1.0", "Stable Diffusion XL Base 1.0", AgentModelType.Image),
                    new ModelInfo("Tongyi-MAI/Z-Image-Turbo", "Tongyi MAI Z Image Turbo", AgentModelType.Image),
                    new ModelInfo("Qwen/Qwen-Image", "Qwen Image", AgentModelType.Image),

                    new ModelInfo("sentence-transformers/all-MiniLM-L6-v2", "Sentence Transformers All MiniLM L6 v2", AgentModelType.Embedding)
                ]
            )
        );
    }
}