using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentProcessPlugin : BaseAgentPlugin, IAgentProcessPlugin
{
    private const int DefaultTimeoutSeconds = 120;
    private const int MaxTimeoutSeconds = 600;

    private List<string> AllowedCommands => LocalAccessGuard.GetAllowedCommands(Configuration);

    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    private int TimeoutSeconds
    {
        get
        {
            var configured = Configuration.GetValueOrDefaultAs<int?>("TimeoutSeconds") ?? DefaultTimeoutSeconds;
            return Math.Min(Math.Max(configured, 1), MaxTimeoutSeconds);
        }
    }

    public async Task<string> RunAsync(string command, string arguments, string? workingDirectory = null)
    {
        var executable = LocalAccessGuard.ResolveCommand(AllowedCommands, command);
        string? resolvedWorkingDirectory = null;

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            resolvedWorkingDirectory = LocalAccessGuard.ResolvePath(AllowedRoots, workingDirectory);
        }

        await LocalAccessGuard.EnsureApprovedAsync(Configuration, $"Run command '{executable} {arguments}'");

        var argumentList = string.IsNullOrWhiteSpace(arguments)
            ? []
            : LocalProcessRunner.SplitArguments(arguments).ToList();

        var chatSessionId = ChatExecutionContext.Current?.SessionId ?? string.Empty;
        var toolCallId = Guid.NewGuid().ToString("N");
        var title = $"Process: {executable} {arguments}".Trim();
        title = title.Length > 120 ? title[..120] : title;
        ChatOutputReporter? outputReporter = null;

        if (!string.IsNullOrWhiteSpace(chatSessionId))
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
            executable,
            argumentList,
            resolvedWorkingDirectory,
            TimeSpan.FromSeconds(TimeoutSeconds),
            null,
            outputReporter?.IsEnabled == true ? outputReporter.AppendLineAsync : null);

        stopwatch.Stop();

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

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(RunAsync, "RunProcess", "Runs an allowed command on this machine and returns its output and exit code. Output streams live into chat when running in a chat session.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}