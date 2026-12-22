using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.BackgroundJobs;

public sealed class FakeJobManager : IHangfireJobManager
{
    public int Enqueued { get; private set; }

    public List<Type> Jobs { get; } = [];

    public List<object?> Args { get; } = [];

    public Task<string> EnqueueAsync<TJob>(object? args = null, string queue = "default", TimeSpan? delay = null)
    {
        Enqueued++;
        Jobs.Add(typeof(TJob));
        Args.Add(args);

        return Task.FromResult(string.Empty);
    }

    public void Reset()
    {
        Enqueued = 0;
        Jobs.Clear();
        Args.Clear();
    }

    public Task<bool> DeleteAsync(string jobId) => Task.FromResult(true);
}