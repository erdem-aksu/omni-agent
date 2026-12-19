using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public static class LocalProcessRunner
{
    private const int MaxOutputChars = 100_000;

    private static readonly Regex AnsiEscapePattern = new(
        @"\x1B\[[0-9;?]*[ -/]*[@-~]|\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)|\x1B[@-Z\\-_]",
        RegexOptions.Compiled
    );

    public static IEnumerable<string> SplitArguments(string arguments)
    {
        var current = new StringBuilder();
        var inQuotes = false;

        foreach (var character in arguments)
        {
            if (character == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && char.IsWhiteSpace(character))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }
            }
            else
            {
                current.Append(character);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }

    public static async Task<string> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        string? workingDirectory,
        TimeSpan timeout,
        ProcessEnvironmentOptions environment,
        string? standardInput = null,
        Func<string, Task>? onOutputLine = null)
    {
        using var process = new Process();
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = standardInput != null,
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment.Clear();

        foreach (var (name, value) in environment.BuildEnvironment())
        {
            startInfo.Environment[name] = value;
        }

        process.StartInfo = startInfo;

        var output = new StringBuilder();
        var lines = new ConcurrentQueue<string>();

        void HandleLine(string? data)
        {
            if (data == null)
            {
                return;
            }

            data = AnsiEscapePattern.Replace(data, string.Empty);

            lock (output)
            {
                if (output.Length < MaxOutputChars)
                {
                    output.AppendLine(data);
                }
            }

            if (onOutputLine != null)
            {
                lines.Enqueue(data);
            }
        }

        process.OutputDataReceived += (_, args) => HandleLine(args.Data);
        process.ErrorDataReceived += (_, args) => HandleLine(args.Data);

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var pumpSource = new CancellationTokenSource();
        var pumpTask = onOutputLine == null
            ? Task.CompletedTask
            : Task.Run(
                async () =>
                {
                    while (!pumpSource.IsCancellationRequested)
                    {
                        if (lines.TryDequeue(out var line))
                        {
                            try
                            {
                                await onOutputLine(line);
                            }
                            catch
                            {
                                // ignore
                            }
                        }
                        else
                        {
                            try
                            {
                                await Task.Delay(25, pumpSource.Token);
                            }
                            catch (OperationCanceledException)
                            {
                                break;
                            }
                        }
                    }
                },
                pumpSource.Token
            );

        async Task FlushLinesAsync()
        {
            pumpSource.Cancel();

            try
            {
                await pumpTask;
            }
            catch
            {
                // ignore
            }

            if (onOutputLine == null)
            {
                return;
            }

            while (lines.TryDequeue(out var line))
            {
                try
                {
                    await onOutputLine(line);
                }
                catch
                {
                    // ignore
                }
            }
        }

        if (standardInput != null)
        {
            await process.StandardInput.WriteAsync(standardInput);
            process.StandardInput.Close();
        }

        using var timeoutSource = new CancellationTokenSource(timeout);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                /* ignore */
            }

            await process.WaitForExitAsync(CancellationToken.None);
            await FlushLinesAsync();
            return $"Timed out after {timeout.TotalSeconds:0}s; process was killed.\n{Truncate(output)}";
        }

        await FlushLinesAsync();

        return $"Exit code: {process.ExitCode}\n{Truncate(output)}";
    }

    private static string Truncate(StringBuilder output)
    {
        lock (output)
        {
            return output.Length > MaxOutputChars ? output.ToString(0, MaxOutputChars) : output.ToString();
        }
    }
}