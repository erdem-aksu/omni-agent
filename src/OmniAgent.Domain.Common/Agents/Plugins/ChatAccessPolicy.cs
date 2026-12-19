using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents.Plugins;

public static class ChatAccessPolicy
{
    // Empty allowlists deny everything, so a freshly configured bot never reacts to strangers.
    public static bool IsAllowed(
        bool isDirectMessage,
        bool allowDirectMessages,
        string chatId,
        IReadOnlyCollection<string> allowedChats,
        string userId,
        IReadOnlyCollection<string> allowedUsers)
    {
        if (isDirectMessage)
        {
            return allowDirectMessages && allowedUsers.Contains(userId);
        }

        return allowedChats.Contains(chatId) && (allowedUsers.Count == 0 || allowedUsers.Contains(userId));
    }
}