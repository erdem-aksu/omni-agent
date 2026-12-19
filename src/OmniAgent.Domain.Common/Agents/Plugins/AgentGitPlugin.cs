using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentGitPlugin : BaseAgentPlugin, IAgentGitPlugin
{
    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    [KernelFunction("GitStatus")]
    [Description("Shows the working tree status of a git repository inside the allowed roots")]
    public async Task<string> GetStatusAsync(string repositoryPath)
    {
        return await RunGitAsync(repositoryPath, ["status", "--short", "--branch"]);
    }

    [KernelFunction("GitDiff")]
    [Description("Shows a summary of uncommitted changes in a git repository inside the allowed roots")]
    public async Task<string> GetDiffAsync(string repositoryPath)
    {
        return await RunGitAsync(repositoryPath, ["diff", "--stat", "--no-ext-diff", "--no-textconv"]);
    }

    [KernelFunction("GitLog")]
    [Description("Shows recent commit history of a git repository inside the allowed roots")]
    public async Task<string> GetLogAsync(string repositoryPath, int maxCount = 20)
    {
        var count = Math.Min(Math.Max(maxCount, 1), 100);
        return await RunGitAsync(repositoryPath, ["log", $"--max-count={count}", "--oneline"]);
    }

    private async Task<string> RunGitAsync(string repositoryPath, string[] arguments)
    {
        var fullPath = LocalAccessGuard.ResolvePath(AllowedRoots, repositoryPath);

        return await LocalProcessRunner.RunAsync(
            "git",
            [
                "-c", "core.fsmonitor=false",
                "-c", $"core.hooksPath={(OperatingSystem.IsWindows() ? "NUL" : "/dev/null")}",
                "-c", "safe.bareRepository=explicit",
                .. arguments
            ],
            fullPath,
            TimeSpan.FromSeconds(60),
            ProcessEnvironment
        );
    }
}