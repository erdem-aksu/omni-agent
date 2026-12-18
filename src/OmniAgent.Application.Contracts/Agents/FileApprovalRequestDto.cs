using System;

namespace OmniAgent.Agents;

public class FileApprovalRequestDto
{
    public string Id { get; set; } = null!;

    public string Action { get; set; } = null!;

    public DateTimeOffset RequestedAtUtc { get; set; }

    public string DirectoryPath { get; set; } = null!;

    public string AgentName { get; set; } = null!;

    public string PluginName { get; set; } = null!;
}