using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Workers;

public class AgentRunCancellationRegistry : ISingletonDependency
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _sources = new();

    public CancellationToken Register(Guid runId, CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _sources[runId] = source;

        return source.Token;
    }

    public void Unregister(Guid runId)
    {
        if (_sources.TryRemove(runId, out var source))
        {
            source.Dispose();
        }
    }

    public void Cancel(Guid? runId)
    {
        var sources = runId.HasValue
            ? _sources.Where(x => x.Key == runId.Value).Select(x => x.Value)
            : _sources.Values;

        foreach (var source in sources)
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // ignore
            }
        }
    }
}