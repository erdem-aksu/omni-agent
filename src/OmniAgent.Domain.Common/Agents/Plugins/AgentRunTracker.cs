using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public sealed class AgentRunTracker
{
    private readonly ConcurrentQueue<AutomationToolCallRecord> _toolCalls = new();
    private readonly ConcurrentDictionary<string, Task<FunctionResult>> _sideEffectCalls =
        new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _rejectedActions = new(StringComparer.Ordinal);
    private readonly Action<string>? _onBudgetExceeded;

    private long _tokens;
    private int _toolCallCount;
    private int _modelRequestCount;
    private string? _exceededReason;

    public AgentRunTracker(AgentRunBudget budget, Action<string>? onBudgetExceeded = null)
    {
        Budget = budget;
        _onBudgetExceeded = onBudgetExceeded;
    }

    public AgentRunBudget Budget { get; }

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

    // Runs an identical side-effecting call once per run and replays its result afterwards,
    // so a retried step cannot repeat a side effect that already happened. A failed call is
    // forgotten and may run again.
    public async Task<(FunctionResult Result, bool Reused, bool Remembered)> ExecuteSideEffectOnceAsync(
        string key,
        Func<Task<FunctionResult>> execute,
        CancellationToken cancellationToken = default)
    {
        if (_sideEffectCalls.TryGetValue(key, out var existing))
        {
            return (await existing.WaitAsync(cancellationToken), true, true);
        }

        if (_sideEffectCalls.Count >= AgentRunLimits.MaxRememberedToolCalls)
        {
            return (await execute(), false, false);
        }

        var completion = new TaskCompletionSource<FunctionResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (!_sideEffectCalls.TryAdd(key, completion.Task))
        {
            var running = await _sideEffectCalls[key].WaitAsync(cancellationToken);

            return (running, true, true);
        }

        try
        {
            var result = await execute();
            completion.SetResult(result);

            return (result, false, true);
        }
        catch (Exception exception)
        {
            _sideEffectCalls.TryRemove(
                new KeyValuePair<string, Task<FunctionResult>>(key, completion.Task)
            );
            completion.SetException(exception);
            _ = completion.Task.Exception;

            throw;
        }
    }

    public void RememberRejection(string action) => _rejectedActions.TryAdd(action, true);

    public bool IsRejected(string action) => _rejectedActions.ContainsKey(action);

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