using OmniAgent.Localization;

namespace OmniAgent.Chats;

[DisableLocalization]
public enum ChatMessageContentType
{
    Text = 0,

    Image = 1,

    File = 2,

    ToolActivity = 3
}