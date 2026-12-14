using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentFileSystemPlugin : BaseAgentPlugin, IAgentFileSystemPlugin
{
    private const int MaxReadChars = 100_000;
    private const long MaxReadBytes = 1_000_000;

    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    private bool AllowDelete => Configuration.GetValueOrDefaultAs<bool>("AllowDelete");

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

    public async Task<string> WriteTextFileAsync(string path, string content, bool overwrite = true)
    {
        var fullPath = ResolveForChange(path);

        if (File.Exists(fullPath) && !overwrite)
        {
            throw new ArgumentException($"File already exists and overwrite is disabled: '{path}'.");
        }

        if (File.Exists(fullPath))
        {
            await EnsurePluginApprovedAsync($"Overwrite file '{fullPath}'");
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(fullPath, content ?? string.Empty);
        return $"Written {fullPath}";
    }

    public Task<string> CreateDirectoryAsync(string path)
    {
        var fullPath = ResolveForChange(path);
        Directory.CreateDirectory(fullPath);
        return Task.FromResult($"Directory ready: {fullPath}");
    }

    public async Task<string> MoveAsync(string sourcePath, string destinationPath)
    {
        var source = ResolveForChange(sourcePath);
        var destination = ResolveForChange(destinationPath);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(source);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(destination);

        await EnsurePluginApprovedAsync($"Move '{source}' to '{destination}'");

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

        return $"Moved {source} -> {destination}";
    }

    public async Task<string> DeleteAsync(string path)
    {
        if (!AllowDelete)
        {
            throw new ArgumentException(
                "Delete is disabled for this plugin. Set AllowDelete to true in the plugin configuration to enable deletion."
            );
        }

        var fullPath = ResolveForChange(path);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(fullPath);

        await EnsurePluginApprovedAsync($"Delete '{fullPath}'");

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

        return $"Deleted {fullPath}";
    }

    private string Resolve(string path)
    {
        return LocalAccessGuard.ResolvePath(AllowedRoots, path);
    }

    // Writing git metadata would let the git plugin run commands chosen by the agent.
    private string ResolveForChange(string path)
    {
        var fullPath = Resolve(path);
        var segments = fullPath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

        if (segments.Any(x => x.Equals(".git", StringComparison.OrdinalIgnoreCase)
                              || x.StartsWith("git~", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"Access denied: '{path}' is inside git metadata.");
        }

        return fullPath;
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(ListDirectoryAsync, "ListDirectory", "Lists the contents of a directory inside the allowed roots"),
            Kernel.CreateFunctionFromMethod(ReadTextFileAsync, "ReadTextFile", "Reads a text file inside the allowed roots (limited size)"),
            Kernel.CreateFunctionFromMethod(WriteTextFileAsync, "WriteTextFile", "Writes text content to a file inside the allowed roots"),
            Kernel.CreateFunctionFromMethod(CreateDirectoryAsync, "CreateDirectory", "Creates a directory inside the allowed roots"),
            Kernel.CreateFunctionFromMethod(MoveAsync, "Move", "Moves or renames a file or directory inside the allowed roots"),
            Kernel.CreateFunctionFromMethod(DeleteAsync, "Delete", "Deletes a file or directory inside the allowed roots (only when AllowDelete is enabled)")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}
