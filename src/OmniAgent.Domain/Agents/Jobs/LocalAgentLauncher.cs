using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OmniAgent.Nodes;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Agents.Jobs;

public class LocalAgentLauncher : ISingletonDependency, IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<LocalAgentLauncher> _logger;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly ConcurrentDictionary<Guid, Process> _processes = new();
    private readonly object _sync = new();

    public LocalAgentLauncher(
        IConfiguration configuration,
        ILogger<LocalAgentLauncher> logger,
        IStringEncryptionService stringEncryptionService)
    {
        _configuration = configuration;
        _logger = logger;
        _stringEncryptionService = stringEncryptionService;
    }

    public bool IsEnabled =>
        _configuration.GetValue<bool?>("LocalAgentLauncher:Enabled") ?? true;

    public bool CanLaunch => IsEnabled && ResolveTarget() != null;

    public bool Manages(Node node) => IsEnabled && !node.IsEnrolled;

    public bool HasTrackedWorker(Guid agentId) =>
        _processes.TryGetValue(agentId, out var process) && !process.HasExited;

    public bool TryStart(Agent agent)
    {
        if (!IsEnabled)
        {
            _logger.LogDebug("Local agent launcher is disabled, not starting a worker process for agent {AgentId}", agent.Id);
            return false;
        }

        // The supervisor and the create/update jobs share this singleton, so only one of them may start a worker.
        lock (_sync)
        {
            if (_processes.TryGetValue(agent.Id, out var existing) && !existing.HasExited)
            {
                _logger.LogInformation(
                    "Local agent worker for '{AgentName}' ({AgentId}) is already running with pid {Pid}",
                    agent.Name,
                    agent.Id,
                    existing.Id
                );
                return true;
            }

            var adoptedPid = FindExistingWorkerPid(agent.Id);
            if (adoptedPid != null)
            {
                try
                {
                    var adoptedProcess = Process.GetProcessById(adoptedPid.Value);
                    if (!adoptedProcess.HasExited)
                    {
                        TrackWorker(agent.Id, agent.Name, adoptedProcess);
                        _logger.LogInformation(
                            "Adopted existing local agent worker for '{AgentName}' ({AgentId}) with pid {Pid}",
                            agent.Name,
                            agent.Id,
                            adoptedProcess.Id
                        );
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to adopt existing local agent worker process {Pid}", adoptedPid.Value);
                }
            }

            var target = ResolveTarget();
            if (target == null)
            {
                _logger.LogWarning(
                    "Local agent launcher could not find OmniAgent.Agent (looked for a source checkout and publish/agent). " +
                    "Set LocalAgentLauncher:ProjectPath or LocalAgentLauncher:ExecutablePath in the server appsettings."
                );
                return false;
            }

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = target.FileName,
                    Arguments = BuildArguments(target, agent.Id),
                    WorkingDirectory = target.WorkingDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                startInfo.Environment["Agent__Id"] = agent.Id.ToString();
                startInfo.Environment["Agent__Name"] = agent.Name;
                startInfo.Environment["Agent__Version"] = agent.Version ?? string.Empty;
                startInfo.Environment["Agent__ClientToken"] = AgentClientTokens.Issue(agent);

                var nodeToken = GetNodeToken(agent);
                if (!string.IsNullOrWhiteSpace(nodeToken))
                {
                    startInfo.Environment["Agent__NodeToken"] = nodeToken;
                }

                var process = Process.Start(startInfo)!;
                TrackWorker(agent.Id, agent.Name, process);

                var agentName = agent.Name;
                process.OutputDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        _logger.LogInformation("[Agent worker {AgentName}] {Line}", agentName, e.Data);
                    }
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        _logger.LogWarning("[Agent worker {AgentName}] {Line}", agentName, e.Data);
                    }
                };

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _logger.LogInformation(
                    "Started local agent worker for '{AgentName}' ({AgentId}) with pid {Pid} via {FileName}",
                    agent.Name,
                    agent.Id,
                    process.Id,
                    target.FileName
                );

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to start local agent worker for '{AgentName}' ({AgentId})", agent.Name, agent.Id);
                return false;
            }
        }
    }

    internal void TrackWorker(Guid agentId, string agentName, Process process)
    {
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => OnWorkerExited(agentId, agentName, process);
        _processes[agentId] = process;
    }

    internal void OnWorkerExited(Guid agentId, string agentName, Process process)
    {
        // A worker that was already replaced must not untrack the process that replaced it.
        _processes.TryRemove(new KeyValuePair<Guid, Process>(agentId, process));

        _logger.LogInformation(
            "Local agent worker for '{AgentName}' ({AgentId}) exited with code {ExitCode}",
            agentName,
            agentId,
            process.ExitCode
        );
    }

    public bool TryStop(Guid agentId)
    {
        lock (_sync)
        {
            var stopped = false;

            if (_processes.TryRemove(agentId, out var process))
            {
                stopped = KillProcess(process);
            }

            if (!IsEnabled)
            {
                return stopped;
            }

            foreach (var pid in FindExistingWorkerPids(agentId))
            {
                try
                {
                    using var existingProcess = Process.GetProcessById(pid);
                    stopped |= KillProcess(existingProcess);
                }
                catch
                {
                    // ignore
                }
            }

            return stopped;
        }
    }

    private bool KillProcess(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return false;
            }

            process.Kill(entireProcessTree: true);

            try
            {
                process.WaitForExit(500);
            }
            catch
            {
                // ignore
            }

            _logger.LogInformation("Stopped local agent worker process {Pid}", process.Id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to stop local agent worker process {Pid}", process.Id);
            return false;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            foreach (var process in _processes.Values)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // ignore
                }
            }

            _processes.Clear();
        }
    }

    public bool TryRestart(Agent agent)
    {
        lock (_sync)
        {
            TryStop(agent.Id);
            return TryStart(agent);
        }
    }

    private string? GetNodeToken(Agent agent)
    {
        if (agent.Node == null)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(agent.Node.Token))
        {
            try
            {
                return _stringEncryptionService.Decrypt(agent.Node.Token);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to decrypt the node token of agent {AgentId}; issuing a new one",
                    agent.Id
                );
            }
        }

        var token = NodeTokens.Generate();
        agent.Node.Token = _stringEncryptionService.Encrypt(token);
        agent.Node.TokenHash = NodeTokens.Hash(token);

        return token;
    }

    private sealed record LaunchTarget(string FileName, string Arguments, string WorkingDirectory, string ArgumentSeparator);

    private static string BuildArguments(LaunchTarget target, Guid agentId) =>
        string.IsNullOrWhiteSpace(target.Arguments)
            ? $"--agent-id {agentId}"
            : $"{target.Arguments}{target.ArgumentSeparator} --agent-id {agentId}";

    private int? FindExistingWorkerPid(Guid agentId)
    {
        var pids = FindExistingWorkerPids(agentId);
        return pids.Count > 0 ? pids[0] : null;
    }

    private List<int> FindExistingWorkerPids(Guid agentId)
    {
        var pids = new List<int>();

        try
        {
            if (OperatingSystem.IsWindows())
            {
                pids.AddRange(FindWorkerPidsWindows(agentId));
            }
            else if (Directory.Exists("/proc"))
            {
                pids.AddRange(FindWorkerPidsLinux(agentId));
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to scan for existing local agent worker processes");
        }

        pids.RemoveAll(pid => pid == Environment.ProcessId);
        return pids.Distinct().ToList();
    }

    private List<int> FindWorkerPidsWindows(Guid agentId)
    {
        var script =
            "Get-CimInstance Win32_Process | " +
            "Where-Object { $_.Name -notin @('powershell.exe', 'pwsh.exe') -and $_.CommandLine -like '*OmniAgent.Agent*' " +
            "-and $_.CommandLine -like '*--agent-id*' -and $_.CommandLine -like '*" + agentId + "*' } | " +
            "Select-Object -ExpandProperty ProcessId";

        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script);

        var result = new List<int>();
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();

        if (!process.WaitForExit(10000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // ignore
            }

            return result;
        }

        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(line, out var pid))
            {
                result.Add(pid);
            }
        }

        return result;
    }

    private List<int> FindWorkerPidsLinux(Guid agentId)
    {
        var result = new List<int>();

        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(directory), out var pid) || pid == Environment.ProcessId)
            {
                continue;
            }

            try
            {
                var cmdlinePath = Path.Combine(directory, "cmdline");
                if (!File.Exists(cmdlinePath))
                {
                    continue;
                }

                var commandLine = File.ReadAllText(cmdlinePath).Replace('\0', ' ');
                if (MatchesWorkerCommandLine(commandLine, agentId))
                {
                    result.Add(pid);
                }
            }
            catch
            {
                // ignore
            }
        }

        return result;
    }

    private static bool MatchesWorkerCommandLine(string commandLine, Guid agentId) =>
        commandLine.Contains("OmniAgent.Agent", StringComparison.OrdinalIgnoreCase)
        && commandLine.Contains("--agent-id", StringComparison.OrdinalIgnoreCase)
        && commandLine.Contains(agentId.ToString(), StringComparison.OrdinalIgnoreCase);

    private LaunchTarget? ResolveTarget()
    {
        var executablePath = _configuration["LocalAgentLauncher:ExecutablePath"];
        if (!string.IsNullOrWhiteSpace(executablePath) && File.Exists(executablePath))
        {
            return new LaunchTarget(executablePath, string.Empty, Path.GetDirectoryName(executablePath)!, string.Empty);
        }

        var projectPath = _configuration["LocalAgentLauncher:ProjectPath"];
        if (!string.IsNullOrWhiteSpace(projectPath) && File.Exists(projectPath))
        {
            return DotnetRunTarget(projectPath);
        }

        var ancestors = GetAncestors(Environment.CurrentDirectory)
            .Concat(GetAncestors(AppContext.BaseDirectory))
            .Distinct()
            .ToList();

        foreach (var directory in ancestors)
        {
            var executableName = OperatingSystem.IsWindows() ? "OmniAgent.Agent.exe" : "OmniAgent.Agent";
            var candidate = Path.Combine(directory, "publish", "agent", executableName);
            if (File.Exists(candidate))
            {
                return new LaunchTarget(candidate, string.Empty, Path.GetDirectoryName(candidate)!, string.Empty);
            }
        }

        foreach (var directory in ancestors)
        {
            var candidate = Path.Combine(directory, "src", "OmniAgent.Agent", "OmniAgent.Agent.csproj");
            if (File.Exists(candidate))
            {
                return DotnetRunTarget(candidate);
            }
        }

        return null;
    }

    private LaunchTarget DotnetRunTarget(string projectPath)
    {
        var dotnetPath = _configuration["LocalAgentLauncher:DotnetPath"];
        if (string.IsNullOrWhiteSpace(dotnetPath))
        {
            dotnetPath = "dotnet";
        }

        return new LaunchTarget(
            dotnetPath,
            $"run --project \"{projectPath}\" --no-launch-profile",
            Path.GetDirectoryName(projectPath)!,
            " --"
        );
    }

    private static IEnumerable<string> GetAncestors(string startPath)
    {
        var directory = new DirectoryInfo(startPath);

        for (var i = 0; i < 10 && directory != null; i++)
        {
            yield return directory.FullName;
            directory = directory.Parent;
        }
    }
}