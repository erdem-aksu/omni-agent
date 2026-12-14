using Microsoft.AspNetCore.Mvc.Razor.Internal;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.AspNetCore.Mvc.UI.Theming;

namespace OmniAgent.Blazor.Pages;

public abstract class OmniAgentPageBase : AbpPage
{
    [RazorInject]
    public IStringLocalizer<OmniAgentResource> L { get; set; } = null!;

    [RazorInject]
    public IThemeManager ThemeManager { get; set; } = null!;
}