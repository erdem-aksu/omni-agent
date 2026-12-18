using System;
using System.Threading.Tasks;
using OmniAgent.Clock;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor.Services;

public class UserTimeZoneState(ISettingProvider settingProvider, ITimezoneProvider timezoneProvider) : IScopedDependency
{
    private Task? _loadTask;

    public string? TimeZoneId { get; private set; }

    public TimeZoneInfo? Zone { get; private set; }

    public bool IsLoaded { get; private set; }

    public event EventHandler? Changed;

    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    public async Task RefreshAsync()
    {
        await LoadAsync();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public DateTime ToLocal(DateTime utc) => ZonedTime.ToLocal(utc, Zone);

    public DateTime ToUtc(DateTime value) => ZonedTime.ToUtc(value, Zone);

    public DateTime? ToLocalDate(DateTime? utc, int addDays = 0) =>
        utc.HasValue ? ToLocal(utc.Value).AddDays(addDays).Date : null;

    public DateTime? ToUtcDayStart(DateTime? localDate, int addDays = 0) =>
        localDate.HasValue ? ToUtc(localDate.Value.Date.AddDays(addDays)) : null;

    private async Task LoadAsync()
    {
        TimeZoneId = await settingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);
        Zone = ResolveZone(TimeZoneId);
        IsLoaded = true;
    }

    private TimeZoneInfo? ResolveZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return null;
        }

        try
        {
            return timezoneProvider.GetTimeZoneInfo(timeZoneId);
        }
        catch
        {
            // ignore
            return null;
        }
    }
}