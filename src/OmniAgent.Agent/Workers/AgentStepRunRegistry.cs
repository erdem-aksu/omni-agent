using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Workers;

/// <summary>
/// Makes a dispatched step run at most once per step run id, even when the server delivers it twice.
/// </summary>
public class AgentStepRunRegistry : ISingletonDependency
{
    private static readonly TimeSpan CompletedRetention = TimeSpan.FromHours(1);

    private const int MaxCompletedEntries = 1000;

    private readonly ConcurrentDictionary<Guid, Lazy<Task<AgentStepDispatchResultDto>>> _inFlight = new();
    private readonly ConcurrentDictionary<Guid, (DateTime CompletedAtUtc, AgentStepDispatchResultDto Result)> _completed = new();

    public async Task<AgentStepDispatchResultDto> ExecuteOnceAsync(
        Guid stepRunId,
        Func<Task<AgentStepDispatchResultDto>> factory)
    {
        if (_completed.TryGetValue(stepRunId, out var completed))
        {
            return completed.Result;
        }

        var lazy = _inFlight.GetOrAdd(
            stepRunId,
            _ => new Lazy<Task<AgentStepDispatchResultDto>>(factory, LazyThreadSafetyMode.ExecutionAndPublication)
        );

        try
        {
            var result = await lazy.Value;

            if (!result.Busy)
            {
                Remember(stepRunId, result);
            }

            return result;
        }
        finally
        {
            _inFlight.TryRemove(new KeyValuePair<Guid, Lazy<Task<AgentStepDispatchResultDto>>>(stepRunId, lazy));
        }
    }

    private void Remember(Guid stepRunId, AgentStepDispatchResultDto result)
    {
        _completed[stepRunId] = (DateTime.UtcNow, result);

        if (_completed.Count <= MaxCompletedEntries)
        {
            return;
        }

        var cutoff = DateTime.UtcNow - CompletedRetention;

        foreach (var pair in _completed.Where(x => x.Value.CompletedAtUtc < cutoff).ToList())
        {
            _completed.TryRemove(pair.Key, out _);
        }

        foreach (var pair in _completed.OrderBy(x => x.Value.CompletedAtUtc).Take(_completed.Count - MaxCompletedEntries).ToList())
        {
            _completed.TryRemove(pair.Key, out _);
        }
    }
}