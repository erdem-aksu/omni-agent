using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.ObjectExtending;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerFileWatchManager : ITransientDependency
{
    private const long DebounceMilliseconds = 2000;

    private readonly IClock _clock;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly ConcurrentDictionary<Guid, long> _lastTriggerTicks = new();

    public UniversalAgentWorkerFileWatchManager(IClock clock, IAbpLazyServiceProvider lazyServiceProvider)
    {
        _clock = clock;
        LazyServiceProvider = lazyServiceProvider;
    }

    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private UniversalAgentWorker Worker => LazyServiceProvider.LazyGetRequiredService<UniversalAgentWorker>();

    public List<AutomationDto> FileWatchAutomations { get; } = [];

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
    }

    private void OnFileEvent(AutomationDto automation, WatcherChangeTypes changeType, string fullPath)
    {
        if (!FileWatchTriggerMatcher.IsMatch(fullPath, automation.WatchFilter))
        {
            return;
        }

        var now = Environment.TickCount64;
        if (_lastTriggerTicks.TryGetValue(automation.Id, out var last) && now - last < DebounceMilliseconds)
        {
            return;
        }

        _lastTriggerTicks[automation.Id] = now;

        _ = Task.Run(
            async () =>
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
            },
            Worker.WorkerStoppingToken
        );
    }

    private string L(string name)
    {
        return new Volo.Abp.Localization.FixedLocalizableString(name).Value;
    }
}
