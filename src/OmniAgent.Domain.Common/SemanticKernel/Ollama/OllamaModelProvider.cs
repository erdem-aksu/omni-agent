using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.Ollama;

public class OllamaModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.Ollama;
    public override Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            GetStaticModels(
                () =>
                [
                    new ModelInfo("llama3.1", "Llama 3.1", AgentModelType.Text),
                    new ModelInfo("llama3.2", "Llama 3.2", AgentModelType.Text),
                    new ModelInfo("llama3.3", "Llama 3.3", AgentModelType.Text),
                    new ModelInfo("llama3", "Llama 3", AgentModelType.Text),
                    new ModelInfo("llama2", "Llama 2", AgentModelType.Text),

                    // Mistral models
                    new ModelInfo("mistral", "Mistral", AgentModelType.Text),

                    // Qwen models
                    new ModelInfo("qwen3", "Qwen 3", AgentModelType.Text),
                    new ModelInfo("qwen2.5", "Qwen 2.5", AgentModelType.Text),
                    new ModelInfo("qwen2.5-coder", "Qwen 2.5 Coder", AgentModelType.Text),

                    // DeepSeek models
                    new ModelInfo("deepseek-r1", "DeepSeek R1", AgentModelType.Text),
                    new ModelInfo("deepseek-v3", "DeepSeek V3", AgentModelType.Text),
                    new ModelInfo("deepseek-v3.1", "DeepSeek V3.1", AgentModelType.Text),
                    new ModelInfo("deepseek-v3.2", "DeepSeek V3.2", AgentModelType.Text),

                    // Phi models
                    new ModelInfo("phi3", "Phi-3", AgentModelType.Text),

                    // Gemma models
                    new ModelInfo("gemma2", "Gemma 2", AgentModelType.Text),

                    // Code models
                    new ModelInfo("codellama", "Code Llama", AgentModelType.Text),
                    new ModelInfo("granite-code", "Granite Code", AgentModelType.Text),

                    // Vision models
                    new ModelInfo("llava", "LLaVA", AgentModelType.Image),

                    // Embedding models
                    new ModelInfo("nomic-embed-text", "Nomic Embed Text", AgentModelType.Embedding),
                    new ModelInfo("mxbai-embed-large", "MXBai Embed Large", AgentModelType.Embedding)
                ]
            )
        );
    }
}