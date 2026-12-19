using System;

namespace OmniAgent.Agents;

public class ApprovalRequestDto
{
    public Guid Id { get; set; }

    public string Action { get; set; } = null!;

    public bool AnswerRequired { get; set; }

    public DateTime RequestedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public string? AgentName { get; set; }

    public string? PluginName { get; set; }

    public string? NodeName { get; set; }
}