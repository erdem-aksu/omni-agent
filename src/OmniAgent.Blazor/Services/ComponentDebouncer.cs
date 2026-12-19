using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Timer = System.Timers.Timer;

namespace OmniAgent.Blazor.Services;

public class ComponentDebouncer : IDisposable, ITransientDependency
{
    private Timer? timer;

    public void Debounce(int interval, Func<Task> action)
    {
        timer?.Stop();
        timer = null;

        timer = new Timer { Interval = interval, Enabled = false, AutoReset = false };
        timer.Elapsed += (_, _) =>
        {
            if (timer == null)
            {
                return;
            }

            timer?.Stop();
            timer = null;

            try
            {
                Task.Run(action);
            }
            catch (TaskCanceledException)
            {
                //
            }
        };

        timer.Start();
    }

    public void Dispose()
    {
        timer?.Dispose();
    }
}