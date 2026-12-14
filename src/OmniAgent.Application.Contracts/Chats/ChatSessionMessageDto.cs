using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class ChatSessionMessageDto : ExtensibleCreationAuditedEntityDto<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid? AgentId { get; set; }

    public ChatMessageRole Role { get; set; }

    public ChatMessageContentType ContentType { get; set; }

    public string Content { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public DateTime? DeliveredAt { get; set; }
}