using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentFileSystemPlugin : BaseAgentPlugin, IAgentFileSystemPlugin, IAgentEventSourcePlugin
{
    private const int MaxReadChars = 100_000;
    private const long MaxReadBytes = 1_000_000;

    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Lock _pendingLock = new();
    private readonly Dictionary<string, CancellationTokenSource> _pendingEvents = new();

    private IAgentEventPublisher? _eventPublisher;
    private CancellationToken _listeningToken;

    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    private bool AllowDelete => Configuration.GetValueOrDefaultAs<bool>("AllowDelete");

    private List<string> WatchPaths => Configuration.GetValueOrDefaultAs<List<string>>("WatchPaths") ?? [];

    private bool WatchIncludeSubdirectories => Configuration.GetValueOrDefaultAs<bool>("WatchIncludeSubdirectories");

    protected virtual TimeSpan DebounceDelay => TimeSpan.FromSeconds(2);

    private ILogger<AgentFileSystemPlugin>? Logger =>
        LazyServiceProvider.LazyGetService<ILoggerFactory>()?.CreateLogger<AgentFileSystemPlugin>();

    [KernelFunction("ListDirectory")]
    [Description("Lists the contents of a directory inside the allowed roots")]
    public Task<string> ListDirectoryAsync(string path)
    {
        var fullPath = Resolve(path);
        if (!Directory.Exists(fullPath))
        {
            throw new ArgumentException($"Directory not found: '{path}'.");
        }

        var lines = new List<string>();
        foreach (var directory in Directory.EnumerateDirectories(fullPath).OrderBy(d => d))
        {
            lines.Add($"{Path.GetFileName(directory)}/");
        }

        foreach (var file in Directory.EnumerateFiles(fullPath).OrderBy(f => f))
        {
            lines.Add($"{Path.GetFileName(file)} ({new FileInfo(file).Length} bytes)");
        }

        return Task.FromResult(lines.Count == 0 ? "(empty directory)" : string.Join("\n", lines));
    }

    [KernelFunction("ReadTextFile")]
    [Description("Reads a text file inside the allowed roots (limited size)")]
    public async Task<string> ReadTextFileAsync(string path)
    {
        var fullPath = Resolve(path);
        if (!File.Exists(fullPath))
        {
            throw new ArgumentException($"File not found: '{path}'.");
        }

        var info = new FileInfo(fullPath);
        if (info.Length > MaxReadBytes)
        {
            throw new ArgumentException($"File is too large to read ({info.Length} bytes, limit {MaxReadBytes}).");
        }

        var content = await File.ReadAllTextAsync(fullPath);
        return content.Length > MaxReadChars
            ? content[..MaxReadChars] + $"\n... (truncated, {content.Length} chars total)"
            : content;
    }

    [KernelFunction("WriteTextFile")]
    [HasSideEffects]
    [Description("Writes text content to a file inside the allowed roots")]
    [RequiresApprovalByDefault]
    public async Task<string> WriteTextFileAsync(string path, string content, bool overwrite = true)
    {
        var fullPath = ResolveForChange(path);

        if (File.Exists(fullPath) && !overwrite)
        {
            throw new ArgumentException($"File already exists and overwrite is disabled: '{path}'.");
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(fullPath, content ?? string.Empty);
        return $"Written {fullPath}";
    }

    [KernelFunction("CreateDirectory")]
    [HasSideEffects]
    [Description("Creates a directory inside the allowed roots")]
    public Task<string> CreateDirectoryAsync(string path)
    {
        var fullPath = ResolveForChange(path);
        Directory.CreateDirectory(fullPath);
        return Task.FromResult($"Directory ready: {fullPath}");
    }

    [KernelFunction("Move")]
    [HasSideEffects]
    [Description("Moves or renames a file or directory inside the allowed roots")]
    [RequiresApprovalByDefault]
    public Task<string> MoveAsync(string sourcePath, string destinationPath)
    {
        var source = ResolveForChange(sourcePath);
        var destination = ResolveForChange(destinationPath);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(source);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(destination);

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            throw new ArgumentException($"Destination already exists: '{destinationPath}'.");
        }

        var parent = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        if (Directory.Exists(source))
        {
            Directory.Move(source, destination);
        }
        else if (File.Exists(source))
        {
            File.Move(source, destination);
        }
        else
        {
            throw new ArgumentException($"Source not found: '{sourcePath}'.");
        }

        return Task.FromResult($"Moved {source} -> {destination}");
    }

    [KernelFunction("Delete")]
    [HasSideEffects]
    [Description("Deletes a file or directory inside the allowed roots (only when AllowDelete is enabled)")]
    [RequiresApprovalByDefault]
    public Task<string> DeleteAsync(string path)
    {
        if (!AllowDelete)
        {
            throw new ArgumentException(
                "Delete is disabled for this plugin. Set AllowDelete to true in the plugin configuration to enable deletion."
            );
        }

        var fullPath = ResolveForChange(path);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(fullPath);

        if (Directory.Exists(fullPath))
        {
            Directory.Delete(fullPath, recursive: true);
        }
        else if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        else
        {
            throw new ArgumentException($"Path not found: '{path}'.");
        }

        return Task.FromResult($"Deleted {fullPath}");
    }

    public Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        _eventPublisher = eventPublisher;
        _listeningToken = cancellationToken;

        var watchPaths = WatchPaths
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => LocalAccessGuard.ResolvePath(AllowedRoots, x))
            .Distinct(PathComparer)
            .ToList();

        try
        {
            foreach (var watchPath in watchPaths)
            {
                if (!Directory.Exists(watchPath))
                {
                    Logger?.LogWarning("File watch path {WatchPath} does not exist; skipping it", watchPath);
                    continue;
                }

                var watcher = new FileSystemWatcher(watchPath)
                {
                    Filter = "*.*",
                    IncludeSubdirectories = WatchIncludeSubdirectories,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime
                };

                watcher.Created += (_, e) => OnFileChanged(watchPath, e.ChangeType, e.FullPath);
                watcher.Changed += (_, e) => OnFileChanged(watchPath, e.ChangeType, e.FullPath);
                watcher.Deleted += (_, e) => OnFileChanged(watchPath, e.ChangeType, e.FullPath);
                watcher.Renamed += (_, e) => OnFileChanged(watchPath, e.ChangeType, e.FullPath);
                watcher.Error += (_, e) => Logger?.LogWarning(e.GetException(), "File watcher for {WatchPath} failed", watchPath);

                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
        }
        catch
        {
            DisposeWatchers();
            throw;
        }

        return Task.CompletedTask;
    }

    public Task StopListeningAsync(CancellationToken cancellationToken)
    {
        DisposeWatchers();

        using (_pendingLock.EnterScope())
        {
            _eventPublisher = null;

            foreach (var pending in _pendingEvents.Values)
            {
                pending.Cancel();
            }

            _pendingEvents.Clear();
        }

        return Task.CompletedTask;
    }

    protected virtual void OnFileChanged(string watchPath, WatcherChangeTypes changeType, string fullPath)
    {
        if (changeType == WatcherChangeTypes.All)
        {
            return;
        }

        var key = $"{watchPath}|{fullPath}";
        CancellationTokenSource cts;

        using (_pendingLock.EnterScope())
        {
            if (_eventPublisher == null || _listeningToken.IsCancellationRequested)
            {
                return;
            }

            cts = CancellationTokenSource.CreateLinkedTokenSource(_listeningToken);

            if (_pendingEvents.Remove(key, out var existing))
            {
                existing.Cancel();
            }

            _pendingEvents[key] = cts;
        }

        _ = PublishDebouncedAsync(watchPath, changeType, fullPath, key, cts);
    }

    private async Task PublishDebouncedAsync(
        string watchPath,
        WatcherChangeTypes changeType,
        string fullPath,
        string key,
        CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(DebounceDelay, cts.Token);

            bool shouldPublish;
            using (_pendingLock.EnterScope())
            {
                shouldPublish = !cts.IsCancellationRequested
                                && _pendingEvents.TryGetValue(key, out var current)
                                && ReferenceEquals(current, cts);

                if (shouldPublish)
                {
                    _pendingEvents.Remove(key);
                }
            }

            if (!shouldPublish || _eventPublisher is not { } eventPublisher)
            {
                return;
            }

            await eventPublisher.PublishEventAsync(
                "FileChanged",
                new Dictionary<string, string?>
                {
                    ["ChangedFilePath"] = fullPath,
                    ["ChangeType"] = changeType.ToString(),
                    ["WatchPath"] = watchPath
                },
                cts.Token
            );
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "Failed to publish the FileChanged event for {ChangedFilePath}", fullPath);
        }
        finally
        {
            cts.Dispose();
        }
    }

    private void DisposeWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private string Resolve(string path)
    {
        return LocalAccessGuard.ResolvePath(AllowedRoots, path);
    }

    // Writing git metadata would let the git plugin run commands chosen by the agent.
    private string ResolveForChange(string path)
    {
        var fullPath = Resolve(path);
        var segments = fullPath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

        if (segments.Any(
                x => x.Equals(".git", StringComparison.OrdinalIgnoreCase)
                     || x.StartsWith("git~", StringComparison.OrdinalIgnoreCase)
            ))
        {
            throw new ArgumentException($"Access denied: '{path}' is inside git metadata.");
        }

        return fullPath;
    }
}