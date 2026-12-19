using System;

namespace OmniAgent.Agents.Plugins.Email;

public record EmailMessageData(
    uint Uid,
    string Folder,
    string? MessageId,
    string FromAddress,
    string? FromName,
    string ReplyAddress,
    string To,
    string Subject,
    DateTime DateUtc,
    string BodyText,
    string? InReplyTo,
    string? References,
    int AttachmentCount,
    string AttachmentNames);