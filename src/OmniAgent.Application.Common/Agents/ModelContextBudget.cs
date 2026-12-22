using System;
using System.Collections.Generic;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace OmniAgent.Agents;

public static class ModelContextBudget
{
    private const int ImageTokensEstimate = 1000;

    public static int GetEffectiveInputBudget(AgentModelConfigDto config)
    {
        var budget = config.MaxInputTokens > 0 ? config.MaxInputTokens : int.MaxValue;

        if (config.ProviderContextLength is > 0)
        {
            var contextBudget = config.ProviderContextLength.Value
                                - Math.Max(0, config.MaxOutputTokens)
                                - (int) (config.ProviderContextLength.Value * 0.05);

            budget = Math.Min(budget, Math.Max(contextBudget, 1024));
        }

        return budget;
    }

    public static int EstimateTokens(string? text) =>
        string.IsNullOrEmpty(text) ? 0 : Math.Max(1, (int) Math.Ceiling(text.Length / 4.0));

    public static IReadOnlyList<string> TrimToBudget(IReadOnlyList<string> history, int headerTokens, int budget)
    {
        if (budget <= 0 || history.Count == 0)
        {
            return history;
        }

        var remaining = headerTokens;
        var kept = new List<string>();

        for (var i = history.Count - 1; i >= 0; i--)
        {
            var tokens = EstimateTokens(history[i]);

            if (remaining + tokens > budget)
            {
                break;
            }

            kept.Add(history[i]);
            remaining += tokens;
        }

        kept.Reverse();

        return kept;
    }

    public static int EstimateChatHistoryTokens(ChatHistory chatHistory)
    {
        var tokens = 0;

        foreach (var message in chatHistory)
        {
            tokens += EstimateTokens(message.Content);

            foreach (var item in message.Items)
            {
                tokens += item switch
                {
                    TextContent text => ReferenceEquals(text.Text, message.Content) ? 0 : EstimateTokens(text.Text),
                    ImageContent => ImageTokensEstimate,
                    _ => EstimateTokens(item.ToString())
                };
            }
        }

        return tokens;
    }

    public static string? TruncateForPrompt(string? text)
    {
        const int maxChars = 8000;

        if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
        {
            return text;
        }

        return $"{text[..6000]}\n...[truncated {text.Length - maxChars} chars]...\n{text[^2000..]}";
    }
}
