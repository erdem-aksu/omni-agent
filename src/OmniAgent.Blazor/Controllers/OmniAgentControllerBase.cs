using OmniAgent.Localization;
using Volo.Abp.Aspects;
using Volo.Abp.AspNetCore.Mvc;

namespace OmniAgent.Blazor.Controllers;

public abstract class OmniAgentControllerBase : AbpControllerBase
{
    protected OmniAgentControllerBase()
    {
        LocalizationResource = typeof(OmniAgentResource);
        AppliedCrossCuttingConcerns.AddRange(
            [
                AbpCrossCuttingConcerns.FeatureChecking,
                AbpCrossCuttingConcerns.GlobalFeatureChecking
            ]
        );
    }
}
