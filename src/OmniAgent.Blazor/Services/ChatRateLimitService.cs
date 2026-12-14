using System;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;

namespace OmniAgent.Blazor.Services;

public class ChatRateLimitService : ISingletonDependency, IDisposable
{
    private readonly ISettingProvider _settingProvider;

    private PartitionedRateLimiter<string>? _minuteLimiter;
    private PartitionedRateLimiter<string>? _hourLimiter;
    private readonly object _lockObject = new();
    private int _currentMinuteLimit = -1;
    private int _currentHourLimit = -1;

    public ChatRateLimitService(ISettingProvider settingProvider)
    {
        _settingProvider = settingProvider;
    }

    public async Task<bool> IsRequestAllowedAsync(string ipAddress)
    {
        if (string.IsNullOrEmpty(ipAddress))
        {
            return false;
        }

        await EnsureLimitersInitializedAsync();

        if (_minuteLimiter != null)
        {
            using var minuteLease = await _minuteLimiter.AcquireAsync(ipAddress);
            if (!minuteLease.IsAcquired)
            {
                return false;
            }
        }

        if (_hourLimiter != null)
        {
            using var hourLease = await _hourLimiter.AcquireAsync(ipAddress);
            if (!hourLease.IsAcquired)
            {
                return false;
            }
        }

        return true;
    }

    public async Task<RateLimitInfo> GetRateLimitInfoAsync(string ipAddress)
    {
        if (string.IsNullOrEmpty(ipAddress))
        {
            return new RateLimitInfo();
        }

        await EnsureLimitersInitializedAsync();

        var minuteAvailable = 0;
        var hourAvailable = 0;

        if (_minuteLimiter != null && _currentMinuteLimit > 0)
        {
            var minuteStats = _minuteLimiter.GetStatistics(ipAddress);
            minuteAvailable = (int) (minuteStats?.CurrentAvailablePermits ?? _currentMinuteLimit);
        }

        if (_hourLimiter != null && _currentHourLimit > 0)
        {
            var hourStats = _hourLimiter.GetStatistics(ipAddress);
            hourAvailable = (int) (hourStats?.CurrentAvailablePermits ?? _currentHourLimit);
        }

        return new RateLimitInfo(
            minuteAvailable,
            _currentMinuteLimit,
            hourAvailable,
            _currentHourLimit,
            _currentMinuteLimit > 0 || _currentHourLimit > 0
        );
    }

    private async Task EnsureLimitersInitializedAsync()
    {
        var rateLimitPerMinute = await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.Chat.RateLimitRequestsPerMinute);
        var rateLimitPerHour = await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.Chat.RateLimitRequestsPerHour);

        lock (_lockObject)
        {
            if (rateLimitPerMinute != _currentMinuteLimit)
            {
                if (_minuteLimiter != null)
                {
                    _minuteLimiter.Dispose();
                    _minuteLimiter = null;
                }

                if (rateLimitPerMinute > 0)
                {
                    _minuteLimiter = PartitionedRateLimiter.Create<string, string>(
                        resource => RateLimitPartition.GetSlidingWindowLimiter(
                            resource,
                            _ => new SlidingWindowRateLimiterOptions
                            {
                                PermitLimit = rateLimitPerMinute,
                                Window = TimeSpan.FromMinutes(1),
                                SegmentsPerWindow = 6
                            }
                        )
                    );
                }

                _currentMinuteLimit = rateLimitPerMinute;
            }

            if (rateLimitPerHour != _currentHourLimit)
            {
                if (_hourLimiter != null)
                {
                    _hourLimiter.Dispose();
                    _hourLimiter = null;
                }

                if (rateLimitPerHour > 0)
                {
                    _hourLimiter = PartitionedRateLimiter.Create<string, string>(
                        resource => RateLimitPartition.GetSlidingWindowLimiter(
                            resource,
                            _ => new SlidingWindowRateLimiterOptions
                            {
                                PermitLimit = rateLimitPerHour,
                                Window = TimeSpan.FromHours(1),
                                SegmentsPerWindow = 12
                            }
                        )
                    );
                }

                _currentHourLimit = rateLimitPerHour;
            }
        }
    }

    public async Task RefreshLimitersAsync()
    {
        _currentMinuteLimit = -1;
        _currentHourLimit = -1;
        await EnsureLimitersInitializedAsync();
    }

    public void Dispose()
    {
        _minuteLimiter?.Dispose();
        _hourLimiter?.Dispose();
    }

    public record RateLimitInfo(
        int AvailableRequestsThisMinute = 0,
        int MaxRequestsPerMinute = 0,
        int AvailableRequestsThisHour = 0,
        int MaxRequestsPerHour = 0,
        bool IsEnabled = true
    );
}