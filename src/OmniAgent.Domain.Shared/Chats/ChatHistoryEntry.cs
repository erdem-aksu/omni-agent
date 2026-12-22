using System;

namespace OmniAgent.Chats;

/// <summary>
/// One line of a chat history sent to an agent. The summary of older messages has an empty message id.
/// </summary>
public record ChatHistoryEntry(Guid MessageId, string Text);