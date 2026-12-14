using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentExternalAgentPlugin : BaseAgentPlugin, IAgentExternalAgentPlugin
{
    private const int DefaultTimeoutSeconds = 600;
    private const int MaxTimeoutSeconds = 1800;

    private readonly ConcurrentDictionary<string, string> _externalSessions = new();

    private ExternalAgentProfile? Profile => ExternalAgentProfile.GetById(Configuration.GetValueOrDefaultAs<string>("ProfileId"));

    private string? ConfiguredCommand => Configuration.GetValueOrDefaultAs<string>("Command");

    private string ResolvedCommand => !string.IsNullOrWhiteSpace(ConfiguredCommand)
        ? ConfiguredCommand.Trim()
        : Profile?.Command ?? string.Empty;

    private string? ConfiguredArguments => Configuration.GetValueOrDefaultAs<string>("Arguments");

    private string? ResolvedArguments => !string.IsNullOrWhiteSpace(ConfiguredArguments)
        ? ConfiguredArguments
        : Profile?.Arguments;

    private string? ContinuationArguments =>
        !string.IsNullOrWhiteSpace(Configuration.GetValueOrDefaultAs<string>("ContinuationArguments"))
            ? Configuration.GetValueOrDefaultAs<string>("ContinuationArguments")
            : Profile?.ContinuationArguments;

    private string? SessionIdCapturePattern =>
        !string.IsNullOrWhiteSpace(Configuration.GetValueOrDefaultAs<string>("SessionIdCapturePattern"))
            ? Configuration.GetValueOrDefaultAs<string>("SessionIdCapturePattern")
            : Profile?.SessionIdCapturePattern;

    private bool PromptViaStdin => Configuration.GetValueOrDefaultAs<bool?>("PromptViaStdin") ?? Profile?.PromptViaStdin ?? false;

    private bool StreamOutput => Configuration.GetValueOrDefaultAs<bool?>("StreamOutput") ?? true;

    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    private int TimeoutSeconds
    {
        get
        {
            var configured = Configuration.GetValueOrDefaultAs<int?>("TimeoutSeconds") ?? DefaultTimeoutSeconds;
            return Math.Min(Math.Max(configured, 1), MaxTimeoutSeconds);
        }
    }

    public async Task<string> RunAsync(string prompt, string? additionalArguments = null, string? workingDirectory = null)
    {
        var command = ResolvedCommand;

        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException(
                "Access denied: Command is not configured for this plugin. Set Command, or select a ProfileId (for example opencode, claude-code or codex) so a command is resolved."
            );
        }

        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new ArgumentException("A prompt is required.");
        }

        string? resolvedWorkingDirectory = null;
        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            resolvedWorkingDirectory = LocalAccessGuard.ResolvePath(AllowedRoots, workingDirectory);
        }

        await LocalAccessGuard.EnsureApprovedAsync(Configuration, $"Run external agent '{command}'");

        var sessionKey = GetSessionKey(resolvedWorkingDirectory);
        _externalSessions.TryGetValue(sessionKey, out var storedSessionId);

        var argumentList = new List<string>();
        var continuationTemplate = ContinuationArguments;

        if (!string.IsNullOrWhiteSpace(storedSessionId) && !string.IsNullOrWhiteSpace(continuationTemplate))
        {
            argumentList.AddRange(LocalProcessRunner.SplitArguments(continuationTemplate.Replace("{sessionId}", storedSessionId)));
        }
        else if (!string.IsNullOrWhiteSpace(ResolvedArguments))
        {
            argumentList.AddRange(LocalProcessRunner.SplitArguments(ResolvedArguments));
        }

        if (!string.IsNullOrWhiteSpace(additionalArguments))
        {
            argumentList.AddRange(LocalProcessRunner.SplitArguments(additionalArguments));
        }

        string? standardInput = null;
        if (PromptViaStdin)
        {
            standardInput = prompt;
        }
        else
        {
            argumentList.Add(prompt);
        }

        var chatSessionId = ChatExecutionContext.Current?.SessionId ?? string.Empty;
        var toolCallId = Guid.NewGuid().ToString("N");
        var title = $"ExternalAgent: {command}";
        ChatOutputReporter? outputReporter = null;

        if (StreamOutput && !string.IsNullOrWhiteSpace(chatSessionId))
        {
            outputReporter = new ChatOutputReporter(Kernel, chatSessionId, toolCallId, title);
        }

        var stopwatch = Stopwatch.StartNew();

        if (outputReporter?.IsEnabled == true)
        {
            await ChatActivityReporter.ReportAsync(
                Kernel,
                chatSessionId,
                toolCallId,
                title,
                resolvedWorkingDirectory ?? "(default directory)",
                ChatActivityReporter.StatusRunning,
                null,
                null);
        }

        var output = await LocalProcessRunner.RunAsync(
            command,
            argumentList,
            resolvedWorkingDirectory,
            TimeSpan.FromSeconds(TimeoutSeconds),
            standardInput,
            outputReporter?.IsEnabled == true ? outputReporter.AppendLineAsync : null);

        stopwatch.Stop();

        CaptureSessionId(sessionKey, output);

        if (outputReporter?.IsEnabled == true)
        {
            var success = output.StartsWith("Exit code: 0", StringComparison.Ordinal);

            await outputReporter.CompleteAsync(
                success ? ChatActivityReporter.StatusSuccess : ChatActivityReporter.StatusError,
                output.Length > 800 ? output[..800] : output,
                stopwatch.ElapsedMilliseconds);
        }

        return output;
    }

    private string GetSessionKey(string? resolvedWorkingDirectory)
    {
        var chatSessionId = ChatExecutionContext.Current?.SessionId;

        return !string.IsNullOrWhiteSpace(chatSessionId)
            ? $"chat:{chatSessionId}"
            : $"dir:{resolvedWorkingDirectory ?? string.Empty}";
    }

    private void CaptureSessionId(string sessionKey, string output)
    {
        var pattern = SessionIdCapturePattern;

        if (string.IsNullOrWhiteSpace(pattern))
        {
            return;
        }

        try
        {
            var match = Regex.Match(output, pattern);

            if (!match.Success)
            {
                return;
            }

            var captured = match.Groups.Count > 1 ? match.Groups[1].Value : match.Groups[0].Value;

            if (!string.IsNullOrWhiteSpace(captured))
            {
                _externalSessions[sessionKey] = captured;
            }
        }
        catch
        {
            // ignore invalid user pattern
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(RunAsync, "RunExternalAgent", "Runs the configured external agent (e.g. a coding agent or another local AI/CLI agent) with the given prompt and returns its output. Supports profile-based session continuation and live output streaming into chat when enabled.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}