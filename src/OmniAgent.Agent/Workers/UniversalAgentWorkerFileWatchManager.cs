using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.ObjectExtending;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerFileWatchManager : ITransientDependency
{
    private readonly IClock _clock;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Lock _pendingLock = new();
    private readonly Dictionary<string, CancellationTokenSource> _pendingTriggers = new();

    public UniversalAgentWorkerFileWatchManager(IClock clock, IAbpLazyServiceProvider lazyServiceProvider)
    {
        _clock = clock;
        LazyServiceProvider = lazyServiceProvider;
    }

    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private UniversalAgentWorker Worker => LazyServiceProvider.LazyGetRequiredService<UniversalAgentWorker>();

    public List<AutomationDto> FileWatchAutomations { get; } = [];

    internal TimeSpan DebounceDelay { get; set; } = TimeSpan.FromSeconds(2);

    public async Task StartAsync()
    {
        foreach (var automation in FileWatchAutomations)
        {
            if (string.IsNullOrWhiteSpace(automation.WatchPath) || !Directory.Exists(automation.WatchPath))
            {
                await Worker.CreateAgentLogAsync(
                    L("AgentLog.InvalidWatchPath"),
                    p => p.AddProperty("AutomationName", automation.Name)
                        .AddProperty("WatchPath", automation.WatchPath ?? string.Empty)
                );
                continue;
            }

            var watcher = new FileSystemWatcher(automation.WatchPath)
            {
                Filter = "*.*",
                IncludeSubdirectories = automation.IncludeSubdirectories,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime
            };

            watcher.Created += (_, e) => OnFileEvent(automation, e.ChangeType, e.FullPath);
            watcher.Changed += (_, e) => OnFileEvent(automation, e.ChangeType, e.FullPath);
            watcher.Deleted += (_, e) => OnFileEvent(automation, e.ChangeType, e.FullPath);
            watcher.Renamed += (_, e) => OnFileEvent(automation, e.ChangeType, e.FullPath);

            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);

            await Worker.CreateAgentLogAsync(
                L("AgentLog.FileWatcherStarted"),
                p => p.AddProperty("AutomationName", automation.Name)
                    .AddProperty("WatchPath", automation.WatchPath)
            );
        }
    }

    public void Stop()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();

        using (_pendingLock.EnterScope())
        {
            foreach (var trigger in _pendingTriggers.Values)
            {
                trigger.Cancel();
            }

            _pendingTriggers.Clear();
        }
    }

    internal void OnFileEvent(AutomationDto automation, WatcherChangeTypes changeType, string fullPath)
    {
        var fileChangeType = ToFileWatchChangeType(changeType);
        if (fileChangeType == FileWatchChangeTypes.None || !automation.WatchChangeTypes.HasFlag(fileChangeType))
        {
            return;
        }

        if (!FileWatchTriggerMatcher.IsMatch(fullPath, automation.WatchFilter))
        {
            return;
        }

        var key = $"{automation.Id}:{fullPath}";
        var cts = CancellationTokenSource.CreateLinkedTokenSource(Worker.WorkerStoppingToken);

        using (_pendingLock.EnterScope())
        {
            if (_pendingTriggers.Remove(key, out var existing))
            {
                existing.Cancel();
            }

            _pendingTriggers[key] = cts;
        }

        _ = RunDebouncedAsync(automation, changeType, fullPath, key, cts);
    }

    private async Task RunDebouncedAsync(
        AutomationDto automation,
        WatcherChangeTypes changeType,
        string fullPath,
        string key,
        CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(DebounceDelay, cts.Token);
        }
        catch (OperationCanceledException)
        {
            cts.Dispose();
            return;
        }

        bool shouldRun;
        using (_pendingLock.EnterScope())
        {
            shouldRun = !cts.IsCancellationRequested
                        && _pendingTriggers.TryGetValue(key, out var current)
                        && ReferenceEquals(current, cts);

            if (shouldRun)
            {
                _pendingTriggers.Remove(key);
            }
        }

        cts.Dispose();

        if (!shouldRun)
        {
            return;
        }

        await TriggerAsync(automation, changeType, fullPath);
    }

    private async Task TriggerAsync(AutomationDto automation, WatcherChangeTypes changeType, string fullPath)
    {
        try
        {
            var context = new AutomationExecutionContext
            {
                Kernel = Worker.Kernel,
                Automation = automation,
                Agent = Worker.Agent,
                IsDryRun = automation.DryRun,
                ExecutionStartTime = _clock.Now,
                UserContext =
                {
                    ["ChangedFilePath"] = fullPath,
                    ["ChangeType"] = changeType.ToString(),
                    ["WatchPath"] = automation.WatchPath ?? string.Empty
                }
            };

            await Worker.EnqueueAutomationAsync(context, Worker.WorkerStoppingToken);
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.FileWatchAutomationFailed"),
                p => p.AddProperty("AutomationName", automation.Name)
                    .AddProperty("ChangedFilePath", fullPath)
                    .AddProperty("Exception", ex.Message)
            );
        }
    }

    private static FileWatchChangeTypes ToFileWatchChangeType(WatcherChangeTypes changeType) =>
        changeType switch
        {
            WatcherChangeTypes.Created => FileWatchChangeTypes.Created,
            WatcherChangeTypes.Changed => FileWatchChangeTypes.Changed,
            WatcherChangeTypes.Deleted => FileWatchChangeTypes.Deleted,
            WatcherChangeTypes.Renamed => FileWatchChangeTypes.Renamed,
            _ => FileWatchChangeTypes.None
        };

    private string L(string name)
    {
        return new Volo.Abp.Localization.FixedLocalizableString(name).Value;
    }
}