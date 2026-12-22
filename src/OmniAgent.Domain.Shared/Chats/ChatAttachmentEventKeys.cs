namespace OmniAgent.Chats;

/// <summary>
/// The event data keys of the attachments of a chat message. The first attachment has no number in its keys.
/// </summary>
public static class ChatAttachmentEventKeys
{
    public const string Data = "AttachmentData";

    public const string Name = "AttachmentName";

    public const string ContentType = "AttachmentContentType";

    public static string At(string key, int index) => index == 0 ? key : $"{key}{index + 1}";
}