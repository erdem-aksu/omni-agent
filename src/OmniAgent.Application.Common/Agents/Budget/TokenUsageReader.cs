using System;
using System.Collections.Generic;

namespace OmniAgent.Agents.Budget;

// Every connector reports usage in its own shape, so the known property names are probed.
public static class TokenUsageReader
{
    public static long Read(IReadOnlyDictionary<string, object?>? metadata, object? innerContent)
    {
        if (metadata != null)
        {
            if (metadata.TryGetValue("Usage", out var usage) && ReadObject(usage) is var fromUsage and > 0)
            {
                return fromUsage;
            }

            if (metadata.TryGetValue("TotalTokenCount", out var total) && total != null)
            {
                return Convert.ToInt64(total);
            }
        }

        return ReadObject(innerContent);
    }

    private static long ReadObject(object? source)
    {
        if (source == null)
        {
            return 0;
        }

        var total = Get(source, "TotalTokenCount") + Get(source, "TotalTokens");

        return total > 0
            ? total
            : Get(source, "InputTokenCount") + Get(source, "OutputTokenCount") +
              Get(source, "PromptEvalCount") + Get(source, "EvalCount");
    }

    private static long Get(object source, string name)
    {
        var value = source.GetType().GetProperty(name)?.GetValue(source);

        return value is int or long ? Convert.ToInt64(value) : 0;
    }
}