using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents.Plugins;

public class ExternalAgentProfile
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public string? Command { get; init; }

    public string? Arguments { get; init; }

    public bool PromptViaStdin { get; init; }

    public string? ContinuationArguments { get; init; }

    public string? SessionIdCapturePattern { get; init; }

    public static readonly ExternalAgentProfile Custom = new() { Id = "custom", DisplayName = "Custom" };

    public static readonly ExternalAgentProfile OpenCode = new()
    {
        Id = "opencode",
        DisplayName = "OpenCode",
        Command = "opencode",
        Arguments = "run",
        ContinuationArguments = "run --session {sessionId}",
        SessionIdCapturePattern = "(ses_[A-Za-z0-9_-]+)"
    };

    public static readonly ExternalAgentProfile ClaudeCode = new()
    {
        Id = "claude-code",
        DisplayName = "Claude Code",
        Command = "claude",
        Arguments = "-p",
        ContinuationArguments = "-p --continue"
    };

    public static readonly ExternalAgentProfile Codex = new()
    {
        Id = "codex",
        DisplayName = "Codex",
        Command = "codex",
        Arguments = "exec",
        ContinuationArguments = "exec resume {sessionId}",
        SessionIdCapturePattern = "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})"
    };

    public static readonly IReadOnlyList<ExternalAgentProfile> All = [Custom, OpenCode, ClaudeCode, Codex];

    public static ExternalAgentProfile? GetById(string? id) =>
        All.FirstOrDefault(x => string.Equals(x.Id, id, System.StringComparison.OrdinalIgnoreCase));
}