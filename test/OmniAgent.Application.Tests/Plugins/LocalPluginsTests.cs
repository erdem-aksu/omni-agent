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

public class LocalPluginsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "omniagent-tests-" + Guid.NewGuid().ToString("N"));

    public LocalPluginsTests()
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

    private static AgentPluginConfigurationDictionary CreateConfiguration(Dictionary<string, object?> values)
    {
        var configuration = new AgentPluginConfigurationDictionary();
        foreach (var (key, value) in values)
        {
            configuration[key] = value;
        }

        return configuration;
    }

    private async Task<AgentFileSystemPlugin> CreateFileSystemPluginAsync(bool allowDelete = false)
    {
        var plugin = new AgentFileSystemPlugin();
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = CreateConfiguration(new Dictionary<string, object?>
                {
                    ["AllowedRoots"] = new List<string> { _root },
                    ["AllowDelete"] = allowDelete,
                    ["RequireApproval"] = false
                }),
                Definition = null!,
                Kernel = null!
            }
        );
        return plugin;
    }

    [Fact]
    public async Task FileSystemPlugin_Should_Write_Read_List_And_Move()
    {
        var plugin = await CreateFileSystemPluginAsync();
        var filePath = Path.Combine(_root, "sub", "hello.txt");

        (await plugin.WriteTextFileAsync(filePath, "hello omniagent")).ShouldContain("Written");
        (await plugin.ReadTextFileAsync(filePath)).ShouldBe("hello omniagent");
        (await plugin.ListDirectoryAsync(Path.Combine(_root, "sub"))).ShouldContain("hello.txt");

        var movedPath = Path.Combine(_root, "moved.txt");
        await plugin.MoveAsync(filePath, movedPath);
        File.Exists(movedPath).ShouldBeTrue();
    }

    [Fact]
    public async Task FileSystemPlugin_Should_Deny_Path_Outside_Root()
    {
        var plugin = await CreateFileSystemPluginAsync();
        var outsidePath = Path.Combine(Path.GetTempPath(), "omniagent-outside-" + Guid.NewGuid().ToString("N") + ".txt");

        var ex = await Should.ThrowAsync<ArgumentException>(
            async () => await plugin.WriteTextFileAsync(outsidePath, "nope")
        );

        ex.Message.ShouldContain("outside the allowed roots");
        File.Exists(outsidePath).ShouldBeFalse();
    }

    [Fact]
    public async Task FileSystemPlugin_Should_Deny_Traversal_Out_Of_Root()
    {
        var plugin = await CreateFileSystemPluginAsync();
        var traversalPath = Path.Combine(_root, "..", "escape.txt");

        await Should.ThrowAsync<ArgumentException>(async () => await plugin.WriteTextFileAsync(traversalPath, "nope"));
    }

    [Fact]
    public async Task FileSystemPlugin_Should_Deny_Delete_Unless_Enabled()
    {
        var plugin = await CreateFileSystemPluginAsync(allowDelete: false);
        var filePath = Path.Combine(_root, "delete-me.txt");
        await File.WriteAllTextAsync(filePath, "x");

        await Should.ThrowAsync<ArgumentException>(async () => await plugin.DeleteAsync(filePath));
        File.Exists(filePath).ShouldBeTrue();

        var deletePlugin = await CreateFileSystemPluginAsync(allowDelete: true);
        await deletePlugin.DeleteAsync(filePath);
        File.Exists(filePath).ShouldBeFalse();
    }

    [Fact]
    public void LocalAccessGuard_Should_Deny_When_No_Roots_Configured()
    {
        Should.Throw<ArgumentException>(() => LocalAccessGuard.ResolvePath([], _root));
    }

    [Fact]
    public void LocalAccessGuard_Should_Allow_Command_Name_And_Deny_Others()
    {
        LocalAccessGuard.ResolveCommand(["dotnet"], "dotnet").ShouldBe("dotnet");
        var path = Path.Combine("tools", "dotnet", "dotnet.exe");
        LocalAccessGuard.ResolveCommand([path], path).ShouldBe(Path.GetFullPath(path));

        Should.Throw<ArgumentException>(() => LocalAccessGuard.ResolveCommand(["dotnet"], path));
        Should.Throw<ArgumentException>(() => LocalAccessGuard.ResolveCommand(["dotnet"], "dotnet.bat"));
        Should.Throw<ArgumentException>(() => LocalAccessGuard.ResolveCommand(["dotnet"], "powershell"));
    }

    [Fact]
    public async Task ProcessPlugin_Should_Run_Allowed_Command()
    {
        var plugin = new AgentProcessPlugin
        {
            LazyServiceProvider = new AbpLazyServiceProvider(
                new ServiceCollection().Configure<ProcessEnvironmentOptions>(_ => { }).BuildServiceProvider()
            )
        };
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = CreateConfiguration(new Dictionary<string, object?>
                {
                    ["AllowedCommands"] = new List<string> { "dotnet" },
                    ["AllowedRoots"] = new List<string> { _root },
                    ["TimeoutSeconds"] = 120,
                    ["RequireApproval"] = false
                }),
                Definition = null!,
                Kernel = null!
            }
        );

        var output = await plugin.RunAsync("dotnet", "--version", _root);

        output.ShouldContain("Exit code: 0");
    }

    [Fact]
    public async Task ProcessPlugin_Should_Deny_Command_Not_In_Allowlist()
    {
        var plugin = new AgentProcessPlugin();
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = CreateConfiguration(new Dictionary<string, object?>
                {
                    ["AllowedCommands"] = new List<string> { "dotnet" },
                    ["AllowedRoots"] = new List<string> { _root }
                }),
                Definition = null!,
                Kernel = null!
            }
        );

        await Should.ThrowAsync<ArgumentException>(
            async () => await plugin.RunAsync("definitely-not-allowed-binary-xyz", "--version", _root)
        );
    }
}
