using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents;

/// <summary>
/// Activity titles and details can quote a chat message, so they are only shown to the user the conversation belongs to.
/// </summary>
public static class AgentActivityRedaction
{
    public static bool CanSeeText(AgentActivityDto activity, IEnumerable<Guid> ownSessionIds, bool isSharedAgent) =>
        activity.ChatSessionId is { } sessionId
            ? ownSessionIds.Contains(sessionId)
            : !isSharedAgent;
}