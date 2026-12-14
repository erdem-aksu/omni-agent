using System;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;

namespace OmniAgent.Agents;

public abstract class AgentModelProviderDefinitionProviderBase : IAgentModelProviderDefinitionProvider
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IStringLocalizerFactory StringLocalizerFactory => LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

    protected Type? LocalizationResource { get; set; } = typeof(OmniAgentResource);

    protected LocalizableString LS(string name) => new(LocalizationResource, name);

    protected IStringLocalizer L
    {
        get
        {
            field ??= CreateLocalizer();

            return field;
        }
    }

    protected IStringLocalizer CreateLocalizer()
    {
        if (LocalizationResource != null)
        {
            return StringLocalizerFactory.Create(LocalizationResource);
        }

        var localizer = StringLocalizerFactory.CreateDefaultOrNull();
        if (localizer == null)
        {
            throw new AbpException($"Set {nameof(LocalizationResource)} or define the default localization resource type (by configuring the {nameof(AbpLocalizationOptions)}.{nameof(AbpLocalizationOptions.DefaultResourceType)}) to be able to use the {nameof(LS)} object!");
        }

        return localizer;
    }

    public abstract void Define(IAgentModelProviderDefinitionContext context);
}