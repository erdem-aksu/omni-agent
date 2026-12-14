using System;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public static class ChatExecutionContext
{
    private static readonly AsyncLocal<ChatTurnState?> CurrentState = new();

    public sealed record ChatTurnState(
        string SessionId,
        Guid? ParentTaskId,
        Guid CorrelationId,
        int Depth);

    public static ChatTurnState? Current => CurrentState.Value;

    public static IDisposable BeginSession(string sessionId) =>
        Push(new ChatTurnState(sessionId, null, Guid.NewGuid(), 0));

    public static IDisposable BeginFromEventData(string? sessionId, Guid? parentTaskId, Guid correlationId, int depth) =>
        Push(new ChatTurnState(sessionId ?? string.Empty, parentTaskId, correlationId == Guid.Empty ? Guid.NewGuid() : correlationId, depth));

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