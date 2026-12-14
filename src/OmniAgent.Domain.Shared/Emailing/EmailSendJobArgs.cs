using System;
using System.Collections.Generic;

namespace OmniAgent.Emailing;

[Serializable]
public class EmailSendJobArgs
{
    public string TemplateName { get; set; } = null!;

    public string? Subject { get; set; }

    public object? Model { get; set; }

    public Type? ModelType
    {
        get => field ??= Model?.GetType();
        set => field = value;
    }

    public string ToAddress { get; set; } = null!;

    public string ToName { get; set; } = null!;

    public string? FromAddress { get; set; }

    public string? FromName { get; set; }

    public string? ReplyToAddress { get; set; }

    public string? ReplyToName { get; set; }

    public IEnumerable<string>? Bcc { get; set; }

    public IEnumerable<string>? Cc { get; set; }

    public IDictionary<string, byte[]>? Attachments { get; set; }

    public IDictionary<string, string>? Headers { get; set; }

    public Guid? UserId { get; set; }

    public string? Culture { get; set; }
}