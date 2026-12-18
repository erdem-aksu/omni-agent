using System;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using OmniAgent.Blazor.Services;
using Volo.Abp.AspNetCore.Components;
using Volo.Abp.Settings;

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

    protected UserTimeZoneState UserTimeZone
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected string FormatDateTime(DateTime? value, string format = "g") =>
        value.HasValue ? UserTimeZone.ToLocal(value.Value).ToString(format, CultureInfo.CurrentCulture) : "-";

    protected ComponentDebouncer ComponentDebouncer
    {
        get => LazyGetRequiredService(ref field);
    } = null!;
}