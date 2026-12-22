using Microsoft.Extensions.Localization;
using OmniAgent.Chats;

namespace OmniAgent.Blazor.Helpers;

public static class ChatResponseLocalizer
{
    public static string Localize(string content, IStringLocalizer localizer) =>
        content == ChatMessageKeys.RunStartFailed ? localizer[content].Value : content;
}