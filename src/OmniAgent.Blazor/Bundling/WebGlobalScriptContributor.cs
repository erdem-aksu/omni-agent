using Volo.Abp.AspNetCore.Mvc.UI.Bundling;
using Volo.Abp.AspNetCore.Mvc.UI.Packages.Bootstrap;
using Volo.Abp.AspNetCore.Mvc.UI.Packages.Prismjs;
using Volo.Abp.Modularity;

namespace OmniAgent.Blazor.Bundling;

[DependsOn(
    typeof(BootstrapScriptContributor),
    typeof(PrismjsScriptBundleContributor)
)]
public class WebGlobalScriptContributor : BundleContributor
{
    public override void ConfigureBundle(BundleConfigurationContext context)
    {
    }
}