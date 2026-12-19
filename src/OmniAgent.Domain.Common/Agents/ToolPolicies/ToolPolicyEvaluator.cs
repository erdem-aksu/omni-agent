using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents.ToolPolicies;

public static class ToolPolicyEvaluator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    public static ToolPolicyMatch? Evaluate(
        IReadOnlyList<AgentToolPolicyRule> rules,
        string pluginName,
        string functionName,
        IReadOnlyDictionary<string, object?>? arguments,
        DateTimeOffset utcNow,
        AutomationRunTracker? tracker = null)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];

            if (rule.IsEnabled
                && IsWildcardMatch(rule.PluginName, pluginName)
                && IsWildcardMatch(rule.FunctionName, functionName)
                && (rule.Condition == null || IsConditionMet(rule.Condition, arguments))
                && (rule.TimeWindow == null || IsInWindow(rule.TimeWindow, utcNow))
                && (rule.RunUsage == null || IsRunUsageReached(rule.RunUsage, tracker)))
            {
                return new ToolPolicyMatch(rule, i + 1);
            }
        }

        return null;
    }

    public static bool IsWildcardMatch(string? pattern, string text)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return true;
        }

        var patternIndex = 0;
        var textIndex = 0;
        var starIndex = -1;
        var starTextIndex = 0;

        while (textIndex < text.Length)
        {
            if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                starIndex = patternIndex++;
                starTextIndex = textIndex;
            }
            else if (patternIndex < pattern.Length
                     && char.ToUpperInvariant(pattern[patternIndex]) == char.ToUpperInvariant(text[textIndex]))
            {
                patternIndex++;
                textIndex++;
            }
            else if (starIndex >= 0)
            {
                patternIndex = starIndex + 1;
                textIndex = ++starTextIndex;
            }
            else
            {
                return false;
            }
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }

    public static bool IsConditionMet(
        ToolPolicyArgumentCondition condition,
        IReadOnlyDictionary<string, object?>? arguments)
    {
        if (arguments == null || !arguments.TryGetValue(condition.ArgumentName, out var raw) || raw == null)
        {
            return false;
        }

        var actual = Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty;
        var expected = condition.Value ?? string.Empty;

        return condition.Operator switch
        {
            ToolPolicyOperator.EqualTo => actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
            ToolPolicyOperator.NotEqualTo => !actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
            ToolPolicyOperator.Contains => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
            ToolPolicyOperator.StartsWith => actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase),
            ToolPolicyOperator.EndsWith => actual.EndsWith(expected, StringComparison.OrdinalIgnoreCase),
            ToolPolicyOperator.Matches => IsRegexMatch(actual, expected),
            _ => CompareNumbers(condition.Operator, actual, expected)
        };
    }

    public static bool IsRunUsageReached(ToolPolicyRunUsageCondition usage, AutomationRunTracker? tracker) =>
        tracker != null
        && (usage.MinToolCalls == null || tracker.ToolCallCount >= usage.MinToolCalls)
        && (usage.MinTokens == null || tracker.Tokens >= usage.MinTokens);

    public static bool IsInWindow(ToolPolicyTimeWindow window, DateTimeOffset utcNow)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, ResolveZone(window.TimeZoneId));
        var time = local.TimeOfDay;
        var start = window.StartTime ?? TimeSpan.Zero;
        var end = window.EndTime ?? TimeSpan.FromDays(1);
        var anyDay = window.Days.Count == 0;

        if (start <= end)
        {
            return (anyDay || window.Days.Contains(local.DayOfWeek)) && time >= start && time < end;
        }

        var previousDay = (DayOfWeek) (((int) local.DayOfWeek + 6) % 7);

        return time >= start
            ? anyDay || window.Days.Contains(local.DayOfWeek)
            : time < end && (anyDay || window.Days.Contains(previousDay));
    }

    private static bool IsRegexMatch(string actual, string pattern)
    {
        try
        {
            return Regex.IsMatch(actual, pattern, RegexOptions.CultureInvariant, RegexTimeout);
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or ArgumentException)
        {
            // ignore
            return false;
        }
    }

    private static bool CompareNumbers(ToolPolicyOperator op, string actual, string expected)
    {
        if (!decimal.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
            || !decimal.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var right))
        {
            return false;
        }

        return op switch
        {
            ToolPolicyOperator.GreaterThan => left > right,
            ToolPolicyOperator.GreaterThanOrEqual => left >= right,
            ToolPolicyOperator.LessThan => left < right,
            ToolPolicyOperator.LessThanOrEqual => left <= right,
            _ => false
        };
    }

    private static TimeZoneInfo ResolveZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // ignore
            return TimeZoneInfo.Utc;
        }
    }
}

public record ToolPolicyMatch(AgentToolPolicyRule Rule, int Position)
{
    public string Label => string.IsNullOrWhiteSpace(Rule.Name)
        ? $"#{Position}"
        : $"#{Position} '{Rule.Name}'";
}