using Microsoft.Extensions.Localization;
using OmniAgent.Chats;

namespace OmniAgent.Blazor.Helpers;

public static class ChatResponseLocalizer
{
    public static string Localize(string content, IStringLocalizer localizer) =>
        content is ChatMessageKeys.RunStartFailed or ChatMessageKeys.AgentNotReconnected ? localizer[content].Value : content;
}