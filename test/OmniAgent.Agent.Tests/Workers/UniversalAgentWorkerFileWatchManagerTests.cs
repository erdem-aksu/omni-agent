using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Shouldly;
using Xunit;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerFileWatchManagerTests
{
    private static readonly string WatchPath = Path.Combine(Path.GetTempPath(), "omniagent-watch");

    private readonly UniversalAgentWorkerTestHost _host = new();

    public UniversalAgentWorkerFileWatchManagerTests() =>
        _host.FileWatchManager.DebounceDelay = TimeSpan.FromMilliseconds(100);

    [Fact]
    public async Task Matching_event_should_enqueue_the_automation_with_the_change_details()
    {
        var automation = CreateAutomation();
        var path = Path.Combine(WatchPath, "report.txt");

        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, path);

        await WaitForEnqueuedAsync(1);
        var context = _host.Worker.Enqueued.ShouldHaveSingleItem();
        context.Automation.ShouldBeSameAs(automation);
        context.UserContext["ChangedFilePath"].ShouldBe(path);
        context.UserContext["ChangeType"].ShouldBe(nameof(WatcherChangeTypes.Created));
        context.UserContext["WatchPath"].ShouldBe(WatchPath);
    }

    [Theory]
    [InlineData(WatcherChangeTypes.Created, FileWatchChangeTypes.Created, true)]
    [InlineData(WatcherChangeTypes.Changed, FileWatchChangeTypes.Changed, true)]
    [InlineData(WatcherChangeTypes.Deleted, FileWatchChangeTypes.Deleted, true)]
    [InlineData(WatcherChangeTypes.Renamed, FileWatchChangeTypes.Renamed, true)]
    [InlineData(WatcherChangeTypes.Renamed, FileWatchChangeTypes.All, true)]
    [InlineData(WatcherChangeTypes.Changed, FileWatchChangeTypes.Created | FileWatchChangeTypes.Deleted, false)]
    [InlineData(WatcherChangeTypes.Created, FileWatchChangeTypes.Changed, false)]
    [InlineData(WatcherChangeTypes.Created, FileWatchChangeTypes.None, false)]
    [InlineData(WatcherChangeTypes.All, FileWatchChangeTypes.All, false)]
    public async Task Event_should_only_trigger_for_the_selected_change_types(
        WatcherChangeTypes changeType,
        FileWatchChangeTypes selected,
        bool expected)
    {
        var automation = CreateAutomation();
        automation.WatchChangeTypes = selected;

        _host.FileWatchManager.OnFileEvent(automation, changeType, Path.Combine(WatchPath, "report.txt"));

        if (expected)
        {
            await WaitForEnqueuedAsync(1);
        }
        else
        {
            await Task.Delay(500);
            _host.Worker.Enqueued.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Event_should_be_ignored_when_the_file_does_not_match_the_filter()
    {
        var automation = CreateAutomation();
        automation.WatchFilter = "*.txt";

        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, Path.Combine(WatchPath, "report.log"));
        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, Path.Combine(WatchPath, "report.txt"));

        await WaitForEnqueuedAsync(1);
        await Task.Delay(500);
        _host.Worker.Enqueued.ShouldHaveSingleItem().UserContext["ChangedFilePath"].ShouldBe(Path.Combine(WatchPath, "report.txt"));
    }

    [Fact]
    public async Task Burst_of_events_for_one_file_should_trigger_once_after_the_last_event()
    {
        _host.FileWatchManager.DebounceDelay = TimeSpan.FromMilliseconds(600);
        var automation = CreateAutomation();
        var path = Path.Combine(WatchPath, "report.txt");

        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, path);
        await Task.Delay(300);
        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Changed, path);
        await Task.Delay(300);
        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Changed, path);

        _host.Worker.Enqueued.ShouldBeEmpty();

        await WaitForEnqueuedAsync(1);
        await Task.Delay(1000);
        _host.Worker.Enqueued.ShouldHaveSingleItem().UserContext["ChangeType"].ShouldBe(nameof(WatcherChangeTypes.Changed));
    }

    [Fact]
    public async Task Events_for_different_files_should_be_debounced_separately()
    {
        var automation = CreateAutomation();

        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, Path.Combine(WatchPath, "a.txt"));
        _host.FileWatchManager.OnFileEvent(automation, WatcherChangeTypes.Created, Path.Combine(WatchPath, "b.txt"));

        await WaitForEnqueuedAsync(2);
        _host.Worker.Enqueued
            .Select(x => x.UserContext["ChangedFilePath"])
            .ShouldBe([Path.Combine(WatchPath, "a.txt"), Path.Combine(WatchPath, "b.txt")], ignoreOrder: true);
    }

    [Fact]
    public async Task Events_for_the_same_file_in_different_automations_should_both_trigger()
    {
        var path = Path.Combine(WatchPath, "report.txt");

        _host.FileWatchManager.OnFileEvent(CreateAutomation(), WatcherChangeTypes.Created, path);
        _host.FileWatchManager.OnFileEvent(CreateAutomation(), WatcherChangeTypes.Created, path);

        await WaitForEnqueuedAsync(2);
    }

    [Fact]
    public async Task Stopping_should_drop_pending_triggers()
    {
        _host.FileWatchManager.DebounceDelay = TimeSpan.FromMilliseconds(300);

        _host.FileWatchManager.OnFileEvent(CreateAutomation(), WatcherChangeTypes.Created, Path.Combine(WatchPath, "report.txt"));
        _host.FileWatchManager.Stop();

        await Task.Delay(800);
        _host.Worker.Enqueued.ShouldBeEmpty();
    }

    private async Task WaitForEnqueuedAsync(int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (_host.Worker.Enqueued.Count < count)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Expected {count} enqueued automation(s) but found {_host.Worker.Enqueued.Count}.");
            }

            await Task.Delay(20);
        }
    }

    private static AutomationDto CreateAutomation() =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Organizer",
            Description = "Sorts files",
            Type = AutomationType.FileWatcher,
            WatchPath = WatchPath
        };
}