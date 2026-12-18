using System;

namespace OmniAgent.Agents.Approvals;

public class ApprovalChannelMessage
{
    public required string RecipientId { get; init; }

    public required string Nonce { get; init; }

    public required string AgentName { get; init; }

    public string? PluginName { get; init; }

    public string? ActionKind { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public string? DetailsUrl { get; init; }
}