using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ApprovalGateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "omniagent-approval-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _approvalDirectory;

    public ApprovalGateTests()
    {
        Directory.CreateDirectory(_root);
        _approvalDirectory = Path.Combine(_root, "approvals");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private async Task<AgentFileSystemPlugin> CreatePluginAsync(int approvalTimeoutSeconds = 30)
    {
        var configuration = new AgentPluginConfigurationDictionary
        {
            ["AllowedRoots"] = new List<string> { _root },
            ["AllowDelete"] = true,
            ["RequireApproval"] = true,
            ["ApprovalDirectory"] = _approvalDirectory,
            ["ApprovalTimeoutSeconds"] = approvalTimeoutSeconds
        };

        var plugin = new AgentFileSystemPlugin();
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

    private async Task<string> WaitForPendingRequestAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var pending = Directory.Exists(_approvalDirectory)
                ? Directory.GetFiles(_approvalDirectory, "pending-*.json").FirstOrDefault()
                : null;
            if (pending != null)
            {
                return pending;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("Approval request file was not created.");
    }

    private static string ApprovalIdFromPending(string pendingPath)
    {
        var fileName = Path.GetFileName(pendingPath);
        return fileName["pending-".Length..^".json".Length];
    }

    [Fact]
    public async Task Delete_Should_Wait_For_Approval_Then_Proceed()
    {
        var plugin = await CreatePluginAsync();
        var filePath = Path.Combine(_root, "delete-me.txt");
        await File.WriteAllTextAsync(filePath, "x");

        var deleteTask = plugin.DeleteAsync(filePath);
        var pendingPath = await WaitForPendingRequestAsync();
        var id = ApprovalIdFromPending(pendingPath);
        await File.WriteAllTextAsync(Path.Combine(_approvalDirectory, id + ".approved"), "");

        var result = await deleteTask;
        result.ShouldContain("Deleted");
        File.Exists(filePath).ShouldBeFalse();
        Directory.GetFiles(_approvalDirectory, "pending-*.json").ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_Should_Fail_When_Rejected()
    {
        var plugin = await CreatePluginAsync();
        var filePath = Path.Combine(_root, "keep-me.txt");
        await File.WriteAllTextAsync(filePath, "x");

        var deleteTask = plugin.DeleteAsync(filePath);
        var pendingPath = await WaitForPendingRequestAsync();
        var id = ApprovalIdFromPending(pendingPath);
        await File.WriteAllTextAsync(Path.Combine(_approvalDirectory, id + ".rejected"), "");

        var ex = await Should.ThrowAsync<ArgumentException>(async () => await deleteTask);
        ex.Message.ShouldContain("rejected");
        File.Exists(filePath).ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_Should_Fail_When_Approval_Times_Out()
    {
        var plugin = await CreatePluginAsync(approvalTimeoutSeconds: 1);
        var filePath = Path.Combine(_root, "timeout-me.txt");
        await File.WriteAllTextAsync(filePath, "x");

        var ex = await Should.ThrowAsync<ArgumentException>(async () => await plugin.DeleteAsync(filePath));

        ex.Message.ShouldContain("timed out");
        File.Exists(filePath).ShouldBeTrue();
    }
}
