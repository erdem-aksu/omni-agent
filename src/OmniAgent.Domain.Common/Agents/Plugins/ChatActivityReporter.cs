using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public static class ChatActivityReporter
{
    // These summaries are read by people, so non-ASCII letters are not escaped.
    private static readonly JsonSerializerOptions SummaryOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public const string StatusRunning = "running";

    public const string StatusSuccess = "success";

    public const string StatusError = "error";

    public const string StatusAwaitingApproval = "awaiting_approval";

    private const int MinValueLength = 40;

    public static IAgentWebChatPlugin? FindWebChatPlugin(Kernel? kernel)
    {
        if (kernel == null
            || !kernel.Data.TryGetValue("Plugins", out var pluginsObj)
            || pluginsObj is not List<IAgentKernelPlugin> plugins)
        {
            return null;
        }

        return plugins.FirstOrDefault(x => x is IAgentWebChatPlugin) as IAgentWebChatPlugin;
    }

    public static async Task ReportAsync(
        Kernel? kernel,
        string sessionId,
        string toolCallId,
        string title,
        string? detail,
        string status,
        string? resultPreview,
        long? durationMs)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        try
        {
            var webChatPlugin = FindWebChatPlugin(kernel);

            if (webChatPlugin == null)
            {
                return;
            }

            var payload = JsonSerializer.Serialize(
                new
                {
                    toolCallId,
                    title,
                    detail = Truncate(detail, 2000),
                    status,
                    resultPreview = Truncate(resultPreview, 2000),
                    durationMs,
                    timestampUtc = DateTime.UtcNow
                }
            );

            await webChatPlugin.SendToolActivityAsync(sessionId, toolCallId, payload);
        }
        catch
        {
            // ignore
        }
    }

    public static Task ReportFromContextAsync(
        Kernel? kernel,
        string toolCallId,
        string title,
        string? detail,
        string status,
        string? resultPreview,
        long? durationMs)
    {
        var sessionId = ChatExecutionContext.Current?.SessionId;

        return string.IsNullOrWhiteSpace(sessionId)
            ? Task.CompletedTask
            : ReportAsync(kernel, sessionId, toolCallId, title, detail, status, resultPreview, durationMs);
    }

    public static async Task ReportOutputLinesAsync(
        Kernel? kernel,
        string sessionId,
        string toolCallId,
        string title,
        StringBuilder outputTail,
        string status,
        long? durationMs,
        string? request = null)
    {
        string tail;

        lock (outputTail)
        {
            tail = outputTail.ToString();
        }

        var detail = string.IsNullOrEmpty(request)
            ? Truncate(tail, 2000)
            : $"{(request.Length <= 300 ? request : $"{request[..300]}...")}\n\n{Truncate(tail, 1500)}";

        await ReportAsync(kernel, sessionId, toolCallId, title, detail, status, null, durationMs);
    }

    public static string SummarizeArguments(KernelArguments? arguments, int maxLength)
    {
        if (arguments == null || arguments.Count == 0)
        {
            return string.Empty;
        }

        var values = arguments.ToDictionary(x => x.Key, x => x.Value?.ToString());
        var valueLimit = GetValueLimit(values, maxLength);

        return JsonSerializer.Serialize(values.ToDictionary(x => x.Key, x => Shorten(x.Value, valueLimit)), SummaryOptions);
    }

    // Short values stay whole and the long ones share what is left, so no field drops out of the summary.
    private static int GetValueLimit(Dictionary<string, string?> values, int maxLength)
    {
        var budget = Math.Max(maxLength - values.Keys.Sum(x => x.Length + 6), 0);
        var remaining = values.Count;

        foreach (var length in values.Values.Select(x => x?.Length ?? 0).Order())
        {
            var share = budget / remaining;

            if (length > share)
            {
                return Math.Max(share, MinValueLength);
            }

            budget -= length;
            remaining--;
        }

        return int.MaxValue;
    }

    private static string? Shorten(string? value, int maxLength) =>
        value == null || value.Length <= maxLength
            ? value
            : $"{value[..maxLength]}... (+{value.Length - maxLength} chars)";

    public static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[^maxLength..];
    }
}

public sealed class ChatOutputReporter(Kernel? kernel, string sessionId, string toolCallId, string title, string? request = null)
{
    private const int FlushIntervalMs = 250;
    private const int MaxTailChars = 4000;

    private readonly StringBuilder _tail = new();
    private DateTime _lastFlushUtc = DateTime.MinValue;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(sessionId) && ChatActivityReporter.FindWebChatPlugin(kernel) != null;

    public async Task AppendLineAsync(string line)
    {
        var shouldFlush = false;

        lock (_tail)
        {
            _tail.AppendLine(line);

            while (_tail.Length > MaxTailChars)
            {
                _tail.Remove(0, Math.Min(1000, _tail.Length));
            }

            if ((DateTime.UtcNow - _lastFlushUtc).TotalMilliseconds >= FlushIntervalMs)
            {
                shouldFlush = true;
                _lastFlushUtc = DateTime.UtcNow;
            }
        }

        if (shouldFlush)
        {
            await ChatActivityReporter.ReportOutputLinesAsync(kernel, sessionId, toolCallId, title, _tail, ChatActivityReporter.StatusRunning, null, request);
        }
    }

    public async Task CompleteAsync(string status, string? resultPreview, long? durationMs)
    {
        lock (_tail)
        {
            _lastFlushUtc = DateTime.UtcNow;
        }

        await ChatActivityReporter.ReportOutputLinesAsync(kernel, sessionId, toolCallId, title, _tail, status, durationMs, request);
        await ChatActivityReporter.ReportAsync(kernel, sessionId, toolCallId, title, null, status, resultPreview, durationMs);
    }
}