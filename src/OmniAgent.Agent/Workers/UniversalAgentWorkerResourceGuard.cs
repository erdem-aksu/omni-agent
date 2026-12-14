using Volo.Abp.DependencyInjection;
using System;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerResourceGuard : ITransientDependency
{
    private readonly Process _process;
    private readonly double _cpuThreshold;
    private readonly double _memoryThreshold;
    private readonly int _cpuQuota;
    private readonly long _memoryLimit;
    private DateTime _lastCpuCheck;
    private TimeSpan _lastProcessorTime;
    private double _lastCpuUsage;
    private double _lastGcMemoryUsagePercent;
    private bool _lastMemoryPressure;

    public UniversalAgentWorkerResourceGuard(IConfiguration configuration)
    {
        _cpuThreshold = configuration.GetValue("Agent:CpuThreshold", 80.0);
        _memoryThreshold = configuration.GetValue("Agent:MemoryThreshold", 80.0);
        _cpuQuota = configuration.GetValue("Agent:CpuQuota", 10000);
        _memoryLimit = configuration.GetValue("Agent:MemoryLimit", 268435456L);
        _process = Process.GetCurrentProcess();
        _lastProcessorTime = _process.TotalProcessorTime;
        _lastCpuCheck = DateTime.UtcNow;
        _lastCpuUsage = 0;
        _lastGcMemoryUsagePercent = 0;
        _lastMemoryPressure = false;
    }

    private void UpdateResourceUsage()
    {
        var now = DateTime.UtcNow;
        var timeDiff = (now - _lastCpuCheck).TotalMilliseconds;

        if (timeDiff < 500)
        {
            return;
        }

        _process.Refresh();
        var currentProcessorTime = _process.TotalProcessorTime;
        var processorTimeDiff = (currentProcessorTime - _lastProcessorTime).TotalMilliseconds;

        if (timeDiff > 0)
        {
            var effectiveCores = _cpuQuota / 100000.0;
            var cpuUsage = processorTimeDiff / timeDiff / effectiveCores * 100;
            _lastCpuUsage = Math.Clamp(cpuUsage, 0, 100);
        }

        _lastCpuCheck = now;
        _lastProcessorTime = currentProcessorTime;

        var memoryInfo = GC.GetGCMemoryInfo();
        _lastGcMemoryUsagePercent = (double) GC.GetTotalMemory(false) / _memoryLimit * 100;
        _lastMemoryPressure = memoryInfo.TotalCommittedBytes > _memoryLimit * 0.9;
    }

    public bool AreResourcesAvailable()
    {
        UpdateResourceUsage();

        if (_lastGcMemoryUsagePercent > _memoryThreshold || _lastMemoryPressure)
        {
            return false;
        }

        if (_lastCpuUsage > _cpuThreshold)
        {
            return false;
        }

        return true;
    }
}