using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace OmniAgent.Plugins;

public class ExternalAgentPluginTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "omniagent-ext-tests-" + Guid.NewGuid().ToString("N"));

    public ExternalAgentPluginTests()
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

    private async Task<AgentExternalAgentPlugin> CreatePluginAsync(Dictionary<string, object?> values)
    {
        var configuration = new AgentPluginConfigurationDictionary
        {
            ["RequireApproval"] = false
        };

        foreach (var (key, value) in values)
        {
            configuration[key] = value;
        }

        var plugin = new AgentExternalAgentPlugin
        {
            LazyServiceProvider = new AbpLazyServiceProvider(
                new ServiceCollection().Configure<ProcessEnvironmentOptions>(_ => { }).BuildServiceProvider()
            )
        };
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = configuration,
                Definition = null!,
                Kernel = null!
            }
        );
        return plugin;
    }

    [Fact]
    public async Task Should_Run_Configured_Command_With_Prompt_Via_Stdin()
    {
        var plugin = await CreatePluginAsync(
            new Dictionary<string, object?>
            {
                ["Command"] = "dotnet",
                ["Arguments"] = "--version",
                ["PromptViaStdin"] = true,
                ["AllowedRoots"] = new List<string> { _root },
                ["TimeoutSeconds"] = 120
            }
        );

        var output = await plugin.RunAsync("hello external agent", workingDirectory: _root);

        output.ShouldContain("Exit code: 0");
    }

    [Fact]
    public async Task Should_Pass_Prompt_As_Argument_By_Default()
    {
        var plugin = await CreatePluginAsync(
            new Dictionary<string, object?>
            {
                ["Command"] = "dotnet",
                ["Arguments"] = "--version",
                ["PromptViaStdin"] = false,
                ["AllowedRoots"] = new List<string> { _root }
            }
        );

        var output = await plugin.RunAsync("some-unique-prompt-token");

        output.ShouldContain("some-unique-prompt-token");
    }

    [Fact]
    public async Task Should_Deny_Working_Directory_Outside_Allowed_Roots()
    {
        var plugin = await CreatePluginAsync(
            new Dictionary<string, object?>
            {
                ["Command"] = "dotnet",
                ["AllowedRoots"] = new List<string> { _root }
            }
        );

        await Should.ThrowAsync<ArgumentException>(
            async () => await plugin.RunAsync("prompt", workingDirectory: Path.GetTempPath())
        );
    }

    [Fact]
    public async Task Should_Deny_When_Command_Not_Configured()
    {
        var plugin = await CreatePluginAsync(new Dictionary<string, object?>());

        await Should.ThrowAsync<ArgumentException>(async () => await plugin.RunAsync("prompt"));
    }
}

public class ExternalAgentPluginBootTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    [Fact]
    public void Should_Discover_ExternalAgent_Plugin()
    {
        var pluginManager = ServiceProvider.GetRequiredService<AgentPluginManager>();

        pluginManager.GetPluginDefinition("ExternalAgent")!.PluginType.ShouldBe(typeof(IAgentExternalAgentPlugin));
    }
}
