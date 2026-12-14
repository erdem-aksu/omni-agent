using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using Microsoft.SemanticKernel.Connectors.Google;
using Microsoft.SemanticKernel.Connectors.HuggingFace;
using Microsoft.SemanticKernel.Connectors.MistralAI;
using Microsoft.SemanticKernel.Connectors.Ollama;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Microsoft.SemanticKernel.TextGeneration;
using OmniAgent.SemanticKernel;
using OmniAgent.SemanticKernel.Anthropic;
using OmniAgent.SemanticKernel.OpenRouter;

namespace OmniAgent.Agents.Plugins;

public class AgentTextGenerationPlugin : BaseAgentPlugin, IAgentTextGenerationPlugin
{
    private readonly Dictionary<Type, Action<PromptExecutionSettings, int?, double?>> _settingSetters = new()
    {
        [typeof(GeminiPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (GeminiPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float) temperature.Value;
            }
        },
        [typeof(AzureOpenAIPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (AzureOpenAIPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float) temperature.Value;
            }
        },
        [typeof(HuggingFacePromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (HuggingFacePromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float) temperature.Value;
            }
        },
        [typeof(MistralAIPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (MistralAIPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float) temperature.Value;
            }
        },
        [typeof(OllamaPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (OllamaPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.NumPredict = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float?) temperature.Value;
            }
        },
        [typeof(OpenAIPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (OpenAIPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (float) temperature.Value;
            }
        },
        [typeof(AnthropicPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (AnthropicPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = (decimal?) temperature.Value;
            }
        },
        [typeof(OpenRouterPromptExecutionSettings)] = (settings, maxTokens, temperature) =>
        {
            var s = (OpenRouterPromptExecutionSettings) settings;
            if (maxTokens.HasValue)
            {
                s.MaxTokens = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                s.Temperature = temperature.Value;
            }
        }
    };

    public async Task<string> GenerateTextAsync(
        string prompt,
        [Description("Optional maximum number of tokens to generate.")]
        int? maxTokens = null,
        [Description("Optional temperature for text generation, controlling creativity.")]
        double? temperature = null)
    {
        try
        {
            var textGenerationService = Kernel.GetRequiredService<ITextGenerationService>();

            var promptExecutionSettings = GetPromptExecutionSettings(maxTokens, temperature);

            var result = await textGenerationService.GetTextContentWithCleanAsync(prompt, promptExecutionSettings);

            return result.Text ?? string.Empty;
        }
        catch (Exception ex)
        {
            throw new Exception($"Error generating text: {ex.Message}");
        }
    }

    private PromptExecutionSettings GetPromptExecutionSettings(int? maxTokens = null, double? temperature = null)
    {
        var promptExecutionSettings = Kernel.Data.TryGetValue("PromptExecutionSettings", out var settings)
            ? settings as PromptExecutionSettings
            : null;
        var clonedSettings = promptExecutionSettings?.Clone() ?? new PromptExecutionSettings();

        if (!maxTokens.HasValue && !temperature.HasValue)
        {
            return clonedSettings;
        }

        if (_settingSetters.TryGetValue(clonedSettings.GetType(), out var setter))
        {
            setter(clonedSettings, maxTokens, temperature);
        }
        else
        {
            clonedSettings.ExtensionData ??= new Dictionary<string, object>();

            if (maxTokens.HasValue)
            {
                clonedSettings.ExtensionData["MaxTokens"] = maxTokens.Value;
            }

            if (temperature.HasValue)
            {
                clonedSettings.ExtensionData["Temperature"] = temperature.Value;
            }
        }

        return clonedSettings;
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GenerateTextAsync, "GenerateText", "Generates text based on the provided prompt")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}