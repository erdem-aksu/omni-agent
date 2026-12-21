using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class ApprovalCreateDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public string ExternalId { get; set; } = null!;

    public Guid AgentId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public string? PluginName { get; set; }

    public string Action { get; set; } = null!;

    public bool AnswerRequired { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }
}