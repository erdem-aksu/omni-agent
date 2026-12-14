using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using OmniAgent.Blazor.Services;
using OmniAgent.Clock;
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

    protected DateTimeHelper DateTimeHelper
    {
        get => LazyGetNonScopedRequiredService(ref field);
    } = null!;

    protected ComponentDebouncer ComponentDebouncer
    {
        get => LazyGetRequiredService(ref field);
    } = null!;
}