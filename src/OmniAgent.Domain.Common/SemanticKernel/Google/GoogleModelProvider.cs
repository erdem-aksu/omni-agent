using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.Google;

public class GoogleModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.Google;
    public override async Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cachedData = await GetCacheAsync(endpoint, cancellationToken);

            if (cachedData != null)
            {
                return cachedData;
            }

            if (string.IsNullOrEmpty(apiKey))
            {
                return [];
            }

            await using var client = new Client(apiKey: apiKey);

            var modelInfos = new List<ModelInfo>();
            var response = await client.Models.ListAsync(
                new ListModelsConfig
                {
                    PageSize = 1000
                }
            );

            do
            {
                var pageModels = response.CurrentPage
                    .Select(ParseModelInfo)
                    .Where(m => m != null)
                    .Cast<ModelInfo>();

                modelInfos.AddRange(pageModels);
            } while (await response.NextPageAsync());

            await SetCacheAsync(modelInfos, endpoint, cancellationToken);

            return modelInfos;
        }
        catch
        {
            return [];
        }
    }

    private ModelInfo? ParseModelInfo(Model model)
    {
        if (string.IsNullOrEmpty(model.Name) || model.SupportedActions == null)
        {
            return null;
        }

        var modelId = model.Name.Replace("models/", "");

        AgentModelType? modelType = null;
        if (modelId.Contains("veo") || modelId.Contains("video"))
        {
            modelType = AgentModelType.Video;
        }
        else if (modelId.Contains("image") || modelId.Contains("nano-banana"))
        {
            modelType = AgentModelType.Image;
        }
        else if (modelId.Contains("audio") || modelId.Contains("music") || modelId.Contains("tts"))
        {
            modelType = AgentModelType.Audio;
        }
        else if (model.SupportedActions.Contains("embedText") || model.SupportedActions.Contains("embedContent"))
        {
            modelType = AgentModelType.Embedding;
        }
        else if (model.SupportedActions.Contains("generateContent"))
        {
            modelType = AgentModelType.Text;
        }

        if (modelType == null)
        {
            return null;
        }

        return new ModelInfo(modelId, string.IsNullOrEmpty(model.DisplayName) ? modelId : $"{model.DisplayName} ({modelId})", modelType.Value);
    }
}