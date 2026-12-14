using Microsoft.Extensions.Localization;
using MudBlazor;
using OmniAgent.Localization;

namespace OmniAgent.Blazor.Services;

public class AppMudLocalizer : MudLocalizer
{
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AppMudLocalizer(IStringLocalizer<OmniAgentResource> localizer) => _localizer = localizer;

    public override LocalizedString this[string key]
    {
        get
        {
            var localized = _localizer[key];
            return localized.ResourceNotFound ? base[key] : localized;
        }
    }

    public override LocalizedString this[string key, params object[] arguments]
    {
        get
        {
            var localized = _localizer[key, arguments];
            return localized.ResourceNotFound ? base[key, arguments] : localized;
        }
    }
}