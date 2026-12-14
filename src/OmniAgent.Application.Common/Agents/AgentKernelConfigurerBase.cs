using System;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public abstract class AgentKernelConfigurerBase : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IStringLocalizer L => LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>();

    protected void ValidateApiKey(string? apiKey, string apiKeyLocalizationKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new UserFriendlyException(L["Validation:Required", L[apiKeyLocalizationKey]]);
        }
    }

    protected static Uri? ResolveEndpoint(string? endpoint)
    {
        return Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) ? endpointUri : null;
    }
}