using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ApprovalDirectoryProtectionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "omniagent-protect-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _parent;
    private readonly string _approvalDirectory;

    public ApprovalDirectoryProtectionTests()
    {
        _parent = Path.Combine(_root, "state");
        _approvalDirectory = Path.Combine(_parent, "approvals");
        Directory.CreateDirectory(_approvalDirectory);
        File.WriteAllText(Path.Combine(_approvalDirectory, "pending.txt"), "x");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // A second plugin without any approval setting, allowed to reach the whole root.
    private async Task<AgentFileSystemPlugin> CreateUnrestrictedPluginAsync()
    {
        var plugin = new AgentFileSystemPlugin();
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = new AgentPluginConfigurationDictionary
                {
                    ["AllowedRoots"] = new List<string> { _root },
                    ["AllowDelete"] = true,
                    ["RequireApproval"] = false
                },
                Definition = null!,
                Kernel = null!
            }
        );
        return plugin;
    }

    private void Protect(bool writeMarker) =>
        LocalAccessGuard.ProtectApprovalDirectory(
            new AgentPluginConfigurationDictionary { ["ApprovalDirectory"] = _approvalDirectory },
            writeMarker
        );

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task File_Plugin_Should_Not_Touch_The_Approval_Directory(bool writeMarker)
    {
        Protect(writeMarker);
        var plugin = await CreateUnrestrictedPluginAsync();
        var inside = Path.Combine(_approvalDirectory, "pending.txt");
        var forged = Path.Combine(_approvalDirectory, "0123.approved");
        var outside = Path.Combine(_root, "outside.txt");
        await File.WriteAllTextAsync(outside, "x");

        await Should.ThrowAsync<ArgumentException>(() => plugin.ListDirectoryAsync(_approvalDirectory));
        await Should.ThrowAsync<ArgumentException>(() => plugin.ReadTextFileAsync(inside));
        await Should.ThrowAsync<ArgumentException>(() => plugin.WriteTextFileAsync(forged, ""));
        await Should.ThrowAsync<ArgumentException>(() => plugin.CreateDirectoryAsync(forged));
        await Should.ThrowAsync<ArgumentException>(() => plugin.MoveAsync(outside, forged));
        await Should.ThrowAsync<ArgumentException>(() => plugin.MoveAsync(inside, Path.Combine(_root, "stolen.txt")));
        await Should.ThrowAsync<ArgumentException>(() => plugin.DeleteAsync(inside));
        await Should.ThrowAsync<ArgumentException>(() => plugin.MoveAsync(_parent, Path.Combine(_root, "renamed")));
        await Should.ThrowAsync<ArgumentException>(() => plugin.DeleteAsync(_parent));

        File.Exists(forged).ShouldBeFalse();
        File.Exists(inside).ShouldBeTrue();
    }

    [Fact]
    public async Task Configuring_A_Plugin_Should_Protect_Its_Directory_From_The_Others()
    {
        var owner = new AgentFileSystemPlugin();
        await owner.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = new AgentPluginConfigurationDictionary { ["ApprovalDirectory"] = _approvalDirectory },
                Definition = null!,
                Kernel = null!
            }
        );
        var plugin = await CreateUnrestrictedPluginAsync();

        await Should.ThrowAsync<ArgumentException>(
            () => plugin.WriteTextFileAsync(Path.Combine(_approvalDirectory, "0123.approved"), "")
        );
    }

    [Theory]
    [InlineData(".git/config")]
    [InlineData("repository/.GIT/hooks/post-index-change")]
    public async Task File_Plugin_Should_Not_Write_Git_Metadata(string relativePath)
    {
        var plugin = await CreateUnrestrictedPluginAsync();

        await Should.ThrowAsync<ArgumentException>(() => plugin.WriteTextFileAsync(Path.Combine(_root, relativePath), "x"));
    }

    [Fact]
    public void Only_The_First_Decision_On_A_File_Request_Should_Win()
    {
        var id = Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(_approvalDirectory, $"pending-{id}.json"), "{}");

        var results = Enumerable.Range(0, 8)
            .AsParallel()
            .WithDegreeOfParallelism(8)
            .Select(i => LocalAccessGuard.DecideApproval(_approvalDirectory, id, i % 2 == 0))
            .ToList();

        results.Count(x => x).ShouldBe(1);
        Directory.GetFiles(_approvalDirectory, $"{id}.*")
            .Count(x => x.EndsWith(".approved") || x.EndsWith(".rejected"))
            .ShouldBe(1);
    }
}