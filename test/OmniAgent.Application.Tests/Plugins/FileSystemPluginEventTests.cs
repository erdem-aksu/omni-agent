using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Plugins.Providers;
using OmniAgent.Nodes;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class FileSystemPluginEventTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "omniagent-fs-events-" + Guid.NewGuid().ToString("N"));

    public FileSystemPluginEventTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void File_changed_event_should_be_defined_on_the_file_system_plugin()
    {
        var context = new AgentPluginDefinitionContext();

        new AgentFileSystemPluginDefinitionProvider().Define(context);

        var definition = context.GetDefinitions()["FileSystem"];
        definition.SupportedNodeKinds.ShouldBe([NodeKind.LocalWorker]);
        definition.FieldDefinitions.ShouldContain(x => x.Name == "WatchPaths");

        var fileChanged = definition.EventDefinitions.ShouldHaveSingleItem();
        fileChanged.Name.ShouldBe("FileChanged");
        fileChanged.EventDataFields.ShouldBe(
            ["EventData.ChangedFilePath", "EventData.ChangeType", "EventData.WatchPath"]
        );
    }

    [Fact]
    public async Task File_change_should_publish_the_file_changed_event_with_the_change_details()
    {
        var plugin = await CreatePluginAsync();
        var publisher = CreatePublisher(out var published);
        var path = Path.Combine(_root, "report.pdf");

        await plugin.StartListeningAsync(publisher, CancellationToken.None);
        try
        {
            plugin.Raise(WatcherChangeTypes.Created, path, _root);

            await WaitUntilAsync(() => Count(published) == 1);

            var (eventName, eventData) = Single(published);
            eventName.ShouldBe("FileChanged");
            eventData["ChangedFilePath"].ShouldBe(path);
            eventData["ChangeType"].ShouldBe(nameof(WatcherChangeTypes.Created));
            eventData["WatchPath"].ShouldBe(_root);
        }
        finally
        {
            await plugin.StopListeningAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Burst_of_changes_for_one_file_should_publish_only_the_last_event()
    {
        var plugin = await CreatePluginAsync();
        var publisher = CreatePublisher(out var published);
        var path = Path.Combine(_root, "report.pdf");

        await plugin.StartListeningAsync(publisher, CancellationToken.None);
        try
        {
            plugin.Raise(WatcherChangeTypes.Created, path, _root);
            plugin.Raise(WatcherChangeTypes.Changed, path, _root);

            await WaitUntilAsync(() => Count(published) == 1);
            await Task.Delay(300);

            var (_, eventData) = Single(published);
            eventData["ChangeType"].ShouldBe(nameof(WatcherChangeTypes.Changed));
        }
        finally
        {
            await plugin.StopListeningAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Stopping_should_drop_pending_changes()
    {
        var plugin = await CreatePluginAsync();
        var publisher = CreatePublisher(out var published);

        await plugin.StartListeningAsync(publisher, CancellationToken.None);
        plugin.Raise(WatcherChangeTypes.Created, Path.Combine(_root, "report.pdf"), _root);
        await plugin.StopListeningAsync(CancellationToken.None);

        await Task.Delay(300);
        Count(published).ShouldBe(0);
    }

    [Fact]
    public async Task Watch_paths_outside_the_allowed_roots_should_be_rejected()
    {
        var outsidePath = Path.Combine(Path.GetTempPath(), "omniagent-fs-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outsidePath);

        var plugin = await CreatePluginAsync(outsidePath);
        var publisher = CreatePublisher(out _);

        try
        {
            var ex = await Should.ThrowAsync<ArgumentException>(
                async () => await plugin.StartListeningAsync(publisher, CancellationToken.None)
            );

            ex.Message.ShouldContain("outside the allowed roots");

            Directory.Exists(outsidePath).ShouldBeTrue();
        }
        finally
        {
            await plugin.StopListeningAsync(CancellationToken.None);

            if (Directory.Exists(outsidePath))
            {
                Directory.Delete(outsidePath, recursive: true);
            }
        }
    }

    private async Task<TestableAgentFileSystemPlugin> CreatePluginAsync(string? watchPath = null)
    {
        var plugin = new TestableAgentFileSystemPlugin();

        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = new AgentPluginConfigurationDictionary
                {
                    ["AllowedRoots"] = new List<string> { _root },
                    ["WatchPaths"] = new List<string> { watchPath ?? _root }
                },
                Definition = null!,
                Kernel = null!
            }
        );

        return plugin;
    }

    private static IAgentEventPublisher CreatePublisher(out List<(string EventName, Dictionary<string, string?> EventData)> published)
    {
        var events = new List<(string EventName, Dictionary<string, string?> EventData)>();
        var publisher = Substitute.For<IAgentEventPublisher>();

        publisher
            .PublishEventAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, string?>>(), Arg.Any<CancellationToken>())
            .Returns(
                call =>
                {
                    lock (events)
                    {
                        events.Add((call.Arg<string>(), call.Arg<Dictionary<string, string?>>()));
                    }

                    return Task.CompletedTask;
                }
            );

        published = events;
        return publisher;
    }

    private static int Count(List<(string EventName, Dictionary<string, string?> EventData)> published)
    {
        lock (published)
        {
            return published.Count;
        }
    }

    private static (string EventName, Dictionary<string, string?> EventData) Single(
        List<(string EventName, Dictionary<string, string?> EventData)> published)
    {
        lock (published)
        {
            return published.ShouldHaveSingleItem();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The expected file change event was not published.");
            }

            await Task.Delay(20);
        }
    }

    private sealed class TestableAgentFileSystemPlugin : AgentFileSystemPlugin
    {
        protected override TimeSpan DebounceDelay => TimeSpan.FromMilliseconds(50);

        public void Raise(WatcherChangeTypes changeType, string fullPath, string watchPath) =>
            OnFileChanged(watchPath, changeType, fullPath);
    }
}