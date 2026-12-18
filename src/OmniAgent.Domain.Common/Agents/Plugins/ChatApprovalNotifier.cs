using System;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

/// <summary>
/// Lets the chat show a tool call as waiting for approval while its request is open on the server.
/// </summary>
public static class ChatApprovalNotifier
{
    private static readonly AsyncLocal<Func<bool?, Task>?> Current = new();

    /// <summary>
    /// The callback gets null when the request is created, then the decision.
    /// </summary>
    public static IDisposable Begin(Func<bool?, Task> onChanged)
    {
        var previous = Current.Value;
        Current.Value = onChanged;

        return new Scope(previous);
    }

    public static Task NotifyRequestedAsync() => NotifyAsync(null);

    public static Task NotifyDecidedAsync(bool approved) => NotifyAsync(approved);

    private static Task NotifyAsync(bool? approved) => Current.Value?.Invoke(approved) ?? Task.CompletedTask;

    private sealed class Scope(Func<bool?, Task>? previous) : IDisposable
    {
        public void Dispose() => Current.Value = previous;
    }
}