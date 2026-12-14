using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class ChatPendingActionDto : FullAuditedEntityDto<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid RequestedByAgentId { get; set; }

    public string? RequestedByAgentName { get; set; }

    public Guid OwnerUserId { get; set; }

    public string ActionType { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string ParametersJson { get; set; } = null!;

    public ChatPendingActionStatus Status { get; set; }

    public string? ResultMessage { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ExecutedAtUtc { get; set; }
}