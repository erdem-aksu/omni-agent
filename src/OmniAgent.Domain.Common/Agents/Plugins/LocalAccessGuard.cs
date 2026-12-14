using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public static class LocalAccessGuard
{
    public const string ApprovalMarkerFileName = ".omniagent-approvals";

    private static readonly ConcurrentDictionary<string, bool> ApprovalDirectories = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
    );

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static List<string> GetAllowedRoots(AgentPluginConfigurationDictionary configuration)
    {
        return configuration.GetValueOrDefaultAs<List<string>>("AllowedRoots") ?? [];
    }

    public static List<string> GetAllowedCommands(AgentPluginConfigurationDictionary configuration)
    {
        return configuration.GetValueOrDefaultAs<List<string>>("AllowedCommands") ?? [];
    }

    public static string ResolvePath(IReadOnlyList<string> allowedRoots, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A path is required.");
        }

        if (allowedRoots.Count == 0)
        {
            throw new ArgumentException(
                "Access denied: AllowedRoots is not configured for this plugin. Set AllowedRoots to the folders this agent may access."
            );
        }

        var fullPath = Path.GetFullPath(path.Trim());

        if (!allowedRoots.Any(root => IsUnderRoot(fullPath, root)))
        {
            throw new ArgumentException(
                $"Access denied: '{path}' is outside the allowed roots ({string.Join(", ", allowedRoots)})."
            );
        }

        EnsureNotApprovalPath(fullPath);

        return fullPath;
    }

    // The marker file extends the protection to other processes on the machine and to path aliases.
    public static void ProtectApprovalDirectory(
        AgentPluginConfigurationDictionary configuration,
        bool writeMarker = false)
    {
        var approvalDirectory = configuration.GetValueOrDefaultAs<string>("ApprovalDirectory")?.Trim();

        if (string.IsNullOrWhiteSpace(approvalDirectory))
        {
            return;
        }

        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(approvalDirectory));

        ApprovalDirectories.TryAdd(fullPath, true);
        ApprovalDirectories.TryAdd(ResolveLinks(fullPath), true);

        if (!writeMarker)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(fullPath);

            using var stream = File.Open(
                Path.Combine(fullPath, ApprovalMarkerFileName),
                FileMode.OpenOrCreate,
                FileAccess.Read,
                FileShare.ReadWrite
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // ignore
        }
    }

    public static void EnsureNotApprovalPath(string fullPath)
    {
        // A colon after the root names an NTFS stream, which can alias a protected folder.
        var hasStream = OperatingSystem.IsWindows()
                        && fullPath[(Path.GetPathRoot(fullPath)?.Length ?? 0)..].Contains(':');

        if (hasStream || IsApprovalPath(fullPath) || IsApprovalPath(ResolveLinks(fullPath)))
        {
            throw new ArgumentException($"Access denied: '{fullPath}' belongs to an approval directory.");
        }
    }

    // Moving or deleting a parent folder would carry the approval directory with it.
    public static void EnsureContainsNoApprovalDirectory(string fullPath)
    {
        EnsureNotApprovalPath(fullPath);

        var realPath = ResolveLinks(fullPath);
        var contains = ApprovalDirectories.Keys.Any(x => IsUnderRoot(x, fullPath) || IsUnderRoot(x, realPath));

        if (!contains && Directory.Exists(fullPath))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            contains = Directory.EnumerateFiles(fullPath, ApprovalMarkerFileName, options).Any();
        }

        if (contains)
        {
            throw new ArgumentException($"Access denied: '{fullPath}' contains an approval directory.");
        }
    }

    public static string ResolveCommand(IReadOnlyList<string> allowedCommands, string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException("A command is required.");
        }

        if (allowedCommands.Count == 0)
        {
            throw new ArgumentException(
                "Access denied: AllowedCommands is not configured for this plugin. Set AllowedCommands to the executables this agent may run."
            );
        }

        var trimmed = command.Trim();
        var isPath = trimmed.Contains('/') || trimmed.Contains('\\');

        if (allowedCommands.Any(allowed => CommandMatches(allowed, trimmed, isPath)))
        {
            return isPath ? Path.GetFullPath(trimmed) : trimmed;
        }

        throw new ArgumentException(
            $"Access denied: command '{command}' is not in the allowed commands ({string.Join(", ", allowedCommands)})."
        );
    }

    public static bool IsApprovalRequired(AgentPluginConfigurationDictionary configuration) =>
        configuration.GetValueOrDefaultAs<bool?>("RequireApproval") ?? true;

    public static async Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action)
    {
        if (!IsApprovalRequired(configuration))
        {
            return;
        }

        var approvalDirectory = configuration.GetValueOrDefaultAs<string>("ApprovalDirectory");
        if (string.IsNullOrWhiteSpace(approvalDirectory))
        {
            throw new ArgumentException(
                "Access denied: RequireApproval is enabled but ApprovalDirectory is not configured."
            );
        }

        var timeoutSeconds = Math.Clamp(
            configuration.GetValueOrDefaultAs<int?>("ApprovalTimeoutSeconds") ?? 300,
            1,
            1800
        );

        ProtectApprovalDirectory(configuration, writeMarker: true);
        Directory.CreateDirectory(approvalDirectory);

        var id = Guid.NewGuid().ToString("N");
        var pendingPath = Path.Combine(approvalDirectory, $"pending-{id}.json");
        var approvedPath = Path.Combine(approvalDirectory, $"{id}.approved");
        var rejectedPath = Path.Combine(approvalDirectory, $"{id}.rejected");
        var claimPath = Path.Combine(approvalDirectory, $"{id}.claim");

        await File.WriteAllTextAsync(
            pendingPath,
            JsonSerializer.Serialize(
                new
                {
                    Id = id,
                    Action = action,
                    RequestedAtUtc = DateTimeOffset.UtcNow
                }
            )
        );

        var deadline = DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (File.Exists(approvedPath))
            {
                DeleteQuietly(pendingPath);
                DeleteQuietly(approvedPath);
                DeleteQuietly(claimPath);
                return;
            }

            if (File.Exists(rejectedPath))
            {
                DeleteQuietly(pendingPath);
                DeleteQuietly(rejectedPath);
                DeleteQuietly(claimPath);
                throw new ArgumentException($"Action was rejected by the approver: {action}");
            }

            await Task.Delay(500);
        }

        DeleteQuietly(pendingPath);
        throw new ArgumentException($"Approval timed out after {timeoutSeconds}s: {action}");
    }

    public static List<PendingPluginApproval> ListPendingApprovals(string approvalDirectory)
    {
        var pendingApprovals = new List<PendingPluginApproval>();

        if (string.IsNullOrWhiteSpace(approvalDirectory) || !Directory.Exists(approvalDirectory))
        {
            return pendingApprovals;
        }

        foreach (var pendingPath in Directory.EnumerateFiles(approvalDirectory, "pending-*.json"))
        {
            var fileName = Path.GetFileName(pendingPath);
            var id = fileName.Length > 13 ? fileName[8..^5] : string.Empty;

            if (!IsValidApprovalId(id) ||
                File.Exists(Path.Combine(approvalDirectory, $"{id}.approved")) ||
                File.Exists(Path.Combine(approvalDirectory, $"{id}.rejected")))
            {
                continue;
            }

            var action = string.Empty;
            var requestedAtUtc = File.GetCreationTimeUtc(pendingPath);

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(pendingPath));

                if (document.RootElement.TryGetProperty("Action", out var actionElement) &&
                    actionElement.ValueKind == JsonValueKind.String)
                {
                    action = actionElement.GetString() ?? string.Empty;
                }

                if (document.RootElement.TryGetProperty("RequestedAtUtc", out var requestedAtElement) &&
                    requestedAtElement.ValueKind == JsonValueKind.String &&
                    DateTimeOffset.TryParse(requestedAtElement.GetString(), out var parsedRequestedAt))
                {
                    requestedAtUtc = parsedRequestedAt.UtcDateTime;
                }
            }
            catch (IOException)
            {
                continue;
            }
            catch (JsonException)
            {
                // ignore
            }

            pendingApprovals.Add(new PendingPluginApproval(id, action, requestedAtUtc, approvalDirectory));
        }

        return pendingApprovals.OrderBy(x => x.RequestedAtUtc).ToList();
    }

    public static bool DecideApproval(string approvalDirectory, string id, bool approved)
    {
        if (string.IsNullOrWhiteSpace(approvalDirectory) || !IsValidApprovalId(id))
        {
            return false;
        }

        if (!File.Exists(Path.Combine(approvalDirectory, $"pending-{id}.json")))
        {
            return false;
        }

        var approvedPath = Path.Combine(approvalDirectory, $"{id}.approved");
        var rejectedPath = Path.Combine(approvalDirectory, $"{id}.rejected");

        if (File.Exists(approvedPath) || File.Exists(rejectedPath))
        {
            return false;
        }

        try
        {
            // CreateNew succeeds for exactly one of several concurrent deciders.
            using var claim = new FileStream(Path.Combine(approvalDirectory, $"{id}.claim"), FileMode.CreateNew);
        }
        catch (IOException)
        {
            return false;
        }

        using var stream = File.Create(approved ? approvedPath : rejectedPath);

        return true;
    }

    private static bool IsApprovalPath(string fullPath)
    {
        if (string.Equals(Path.GetFileName(fullPath), ApprovalMarkerFileName, PathComparison))
        {
            return true;
        }

        for (var current = Path.TrimEndingDirectorySeparator(fullPath);
             !string.IsNullOrEmpty(current);
             current = Path.GetDirectoryName(current))
        {
            if (ApprovalDirectories.ContainsKey(current)
                || File.Exists(Path.Combine(current, ApprovalMarkerFileName)))
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveLinks(string fullPath)
    {
        var current = Path.GetPathRoot(fullPath) ?? string.Empty;
        var segments = fullPath[current.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);

            try
            {
                FileSystemInfo info = File.Exists(current) ? new FileInfo(current) : new DirectoryInfo(current);

                if (info.LinkTarget != null)
                {
                    current = info.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? current;
                }
            }
            catch (IOException)
            {
                // ignore
            }
        }

        return current;
    }

    private static bool IsValidApprovalId(string? id) =>
        id is { Length: 32 } && Guid.TryParseExact(id, "N", out _);

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // ignore
        }
    }

    private static bool CommandMatches(string allowed, string command, bool commandIsPath)
    {
        if (string.IsNullOrWhiteSpace(allowed))
        {
            return false;
        }

        var trimmedAllowed = allowed.Trim();
        var allowedIsPath = trimmedAllowed.Contains('/') || trimmedAllowed.Contains('\\');

        if (allowedIsPath || commandIsPath)
        {
            return allowedIsPath && commandIsPath &&
                   string.Equals(Path.GetFullPath(command), Path.GetFullPath(trimmedAllowed), PathComparison);
        }

        return string.Equals(command, trimmedAllowed, PathComparison) ||
               (OperatingSystem.IsWindows() &&
                string.Equals(WithoutExeExtension(command), WithoutExeExtension(trimmedAllowed), PathComparison));
    }

    private static string WithoutExeExtension(string command) =>
        command.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? command[..^4] : command;

    private static bool IsUnderRoot(string fullPath, string root)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var fullRoot = Path.GetFullPath(root.Trim());
        var rootWithSeparator = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;

        return string.Equals(fullPath, fullRoot, PathComparison) ||
               fullPath.StartsWith(rootWithSeparator, PathComparison);
    }
}

public sealed record PendingPluginApproval(string Id, string Action, DateTimeOffset RequestedAtUtc, string DirectoryPath);
