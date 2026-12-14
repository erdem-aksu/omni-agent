using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Ui.Branding;

namespace OmniAgent.Blazor;

[Dependency(ReplaceServices = true)]
public class OmniAgentBrandingProvider : DefaultBrandingProvider
{
    private IStringLocalizer<OmniAgentResource> _localizer;

    public OmniAgentBrandingProvider(IStringLocalizer<OmniAgentResource> localizer)
    {
        _localizer = localizer;
    }

    public override string AppName => _localizer["AppName"];
}
