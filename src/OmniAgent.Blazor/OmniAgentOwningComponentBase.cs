using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using OmniAgent.Blazor.Services;
using OmniAgent.Clock;
using Volo.Abp.AspNetCore.Components;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor;

public abstract class OmniAgentOwningComponentBase : AbpComponentBase
{
    protected AppDialogService AppDialogService
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected IJSRuntime JSRuntime
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected NavigationManager NavigationManager
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected ISettingProvider SettingProvider
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected AppStateManager AppStateManager
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected DateTimeHelper DateTimeHelper
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected string FormatDateTime(DateTime? value, string format = "g") =>
        value.HasValue
            ? DateTimeHelper.ConvertToTimeZone(value.Value, AppStateManager.TimeZone).ToString(format, CultureInfo.CurrentCulture)
            : "-";

    protected async Task RefreshTimeZoneAsync() =>
        AppStateManager.TimeZone = await SettingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);

    protected DateTime LocalToUtc(DateTime value) => DateTimeHelper.ConvertToUtcTime(value, AppStateManager.TimeZone);

    protected DateTime? LocalDateToUtc(DateTime? value) => value.HasValue ? LocalToUtc(value.Value.Date) : null;

    protected ComponentDebouncer ComponentDebouncer
    {
        get => LazyGetRequiredService(ref field);
    } = null!;
}