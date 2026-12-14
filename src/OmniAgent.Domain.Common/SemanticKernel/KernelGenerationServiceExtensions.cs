using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.TextGeneration;

namespace OmniAgent.SemanticKernel;

public static class KernelGenerationServiceExtensions
{
    private static readonly Regex UnwantedRegex = new(@"<(thinking|think|tool_call|reasoning)>.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    extension(ITextGenerationService textGenerationService)
    {
        public async Task<TextContent> GetTextContentWithCleanAsync(
            string prompt,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            var result = await textGenerationService.GetTextContentAsync(prompt, executionSettings, kernel, cancellationToken);

            result.Text = CleanXml(result.Text);

            return result;
        }
    }

    extension(IChatCompletionService chatCompletionService)
    {
        public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsWithCleanAsync(
            string prompt,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            var results = await chatCompletionService.GetChatMessageContentsAsync(prompt, executionSettings, kernel, cancellationToken);

            foreach (var msg in results)
            {
                msg.Content = CleanXml(msg.Content);
            }

            return results;
        }

        public async Task<ChatMessageContent> GetChatMessageContentWithCleanAsync(
            string prompt,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            var result = await chatCompletionService.GetChatMessageContentAsync(prompt, executionSettings, kernel, cancellationToken);

            result.Content = CleanXml(result.Content);

            return result;
        }

        public async Task<ChatMessageContent> GetChatMessageContentWithCleanAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            var result = await chatCompletionService.GetChatMessageContentAsync(chatHistory, executionSettings, kernel, cancellationToken);

            result.Content = CleanXml(result.Content);

            return result;
        }
    }

    [return: NotNullIfNotNull(nameof(text))]
    private static string? CleanXml(string? text)
    {
        return string.IsNullOrEmpty(text) ? text : UnwantedRegex.Replace(text, "").Trim();
    }
}