using OmniAgent.Localization;
using Volo.Abp.Aspects;
using Volo.Abp.AspNetCore.Mvc;

namespace OmniAgent.Controllers;

public abstract class OmniAgentController : AbpControllerBase
{
    protected OmniAgentController()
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
