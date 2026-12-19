using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace OmniAgent.Agents.Plugins;

public sealed class AutomationRunTracker
{
    private readonly ConcurrentQueue<AutomationToolCallRecord> _toolCalls = new();
    private readonly Action<string>? _onBudgetExceeded;

    private long _tokens;
    private int _toolCallCount;
    private int _modelRequestCount;
    private string? _exceededReason;

    public AutomationRunTracker(AutomationRunBudget budget, Action<string>? onBudgetExceeded = null)
    {
        Budget = budget;
        _onBudgetExceeded = onBudgetExceeded;
    }

    public AutomationRunBudget Budget { get; }

    public long Tokens => Interlocked.Read(ref _tokens);

    public int ToolCallCount => Volatile.Read(ref _toolCallCount);

    public int ModelRequestCount => Volatile.Read(ref _modelRequestCount);

    public string? ExceededReason => Volatile.Read(ref _exceededReason);

    public IReadOnlyCollection<AutomationToolCallRecord> ToolCalls => _toolCalls;

    public void RecordModelRequest(long tokens)
    {
        Interlocked.Increment(ref _modelRequestCount);
        var total = Interlocked.Add(ref _tokens, tokens);

        if (Budget.MaxTokens is { } maxTokens && total > maxTokens)
        {
            Exceed($"The token limit of {maxTokens} was exceeded.");
        }
    }

    public AutomationToolCallRecord BeginToolCall(AutomationToolCallRecord call)
    {
        ThrowIfExceeded();

        var count = Interlocked.Increment(ref _toolCallCount);

        if (Budget.MaxToolCalls is { } maxToolCalls && count > maxToolCalls)
        {
            Exceed($"The tool call limit of {maxToolCalls} was exceeded.");
            ThrowIfExceeded();
        }

        _toolCalls.Enqueue(call);

        return call;
    }

    public void RequireMeasuredTokens(int modelRequests)
    {
        if (Budget.MaxTokens != null && modelRequests > 0 && ModelRequestCount == 0)
        {
            Exceed("The token usage could not be measured, so the run was stopped to keep the token limit.");
        }

        ThrowIfExceeded();
    }

    public void ThrowIfExceeded()
    {
        if (ExceededReason is { } reason)
        {
            throw new AutomationBudgetExceededException(reason);
        }
    }

    public void Exceed(string reason)
    {
        if (Interlocked.CompareExchange(ref _exceededReason, reason, null) == null)
        {
            _onBudgetExceeded?.Invoke(reason);
        }
    }
}