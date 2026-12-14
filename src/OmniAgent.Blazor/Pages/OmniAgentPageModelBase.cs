using OmniAgent.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.AspNetCore.Mvc.UI.Theming;

namespace OmniAgent.Blazor.Pages;

public abstract class OmniAgentPageModelBase : AbpPageModel
{
    protected IThemeManager ThemeManager => LazyServiceProvider.LazyGetRequiredService<IThemeManager>();

    protected OmniAgentPageModelBase()
    {
        LocalizationResourceType = typeof(OmniAgentResource);
    }
}