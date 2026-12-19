using System;
using System.Threading;
using OmniAgent.Chats;

namespace OmniAgent.Agents.Plugins;

public static class ChatExecutionContext
{
    private static readonly AsyncLocal<ChatTurnState?> CurrentState = new();

    public sealed record ChatTurnState(
        string SessionId,
        Guid? ParentTaskId,
        Guid CorrelationId,
        int Depth,
        bool IsExternalChannel = false);

    public static ChatTurnState? Current => CurrentState.Value;

    public static string CallerSessionId => Current switch
    {
        null => string.Empty,
        { IsExternalChannel: true } => ChatCallerSessionIds.ExternalChannel,
        var state => state.SessionId
    };

    public static IDisposable BeginSession(string sessionId) =>
        Push(new ChatTurnState(sessionId, null, Guid.NewGuid(), 0));

    public static IDisposable BeginFromEventData(
        string? sessionId,
        Guid? parentTaskId,
        Guid correlationId,
        int depth,
        bool isExternalChannel = false) =>
        Push(
            new ChatTurnState(
                sessionId ?? string.Empty,
                parentTaskId,
                correlationId == Guid.Empty ? Guid.NewGuid() : correlationId,
                depth,
                isExternalChannel
            )
        );

    private static IDisposable Push(ChatTurnState state)
    {
        var previous = CurrentState.Value;
        CurrentState.Value = state;

        return new Scope(previous);
    }

    private sealed class Scope(ChatTurnState? previous) : IDisposable
    {
        public void Dispose() => CurrentState.Value = previous;
    }
}