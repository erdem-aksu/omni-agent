using System;

namespace OmniAgent.Agents;

public class ApprovalRequestDto
{
    public string Id { get; set; } = null!;

    public Guid? RequestId { get; set; }

    public string Source { get; set; } = "file";

    public string Action { get; set; } = null!;

    public DateTimeOffset RequestedAtUtc { get; set; }

    public string DirectoryPath { get; set; } = null!;

    public string? AgentName { get; set; }

    public string? PluginName { get; set; }

    public string? NodeName { get; set; }
}