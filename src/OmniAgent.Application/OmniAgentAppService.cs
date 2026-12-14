using System;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Localization;
using Volo.Abp.Application.Services;
using Volo.Abp.Aspects;
using Volo.Abp.Authorization;

namespace OmniAgent;

/* Inherit your application services from this class.
 */
public abstract class OmniAgentAppService : ApplicationService
{
    protected IAppObjectMapper AppObjectMapper
    {
        get
        {
            return LazyServiceProvider.LazyGetService<IAppObjectMapper>(provider => provider.GetRequiredService<IAppObjectMapper>());
        }
    }

    protected OmniAgentAppService()
    {
        LocalizationResource = typeof(OmniAgentResource);
        AppliedCrossCuttingConcerns.AddRange(
            [
                AbpCrossCuttingConcerns.FeatureChecking,
                AbpCrossCuttingConcerns.GlobalFeatureChecking
            ]
        );
    }

    protected Guid GetCallerAgentId() =>
        Guid.TryParse(CurrentUser.FindClaim(AgentClientConsts.ClaimType)?.Value, out var agentId)
            ? agentId
            : throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);

    protected void CheckCallerAgent(Guid? agentId)
    {
        if (agentId != GetCallerAgentId())
        {
            throw new AbpAuthorizationException(L["AgentClientNotAuthorized"]);
        }
    }
}