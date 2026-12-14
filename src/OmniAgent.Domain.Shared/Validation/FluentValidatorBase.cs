using System;
using FluentValidation;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using OmniAgent.ObjectExtending;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.ObjectExtending;

namespace OmniAgent.Validation;

public abstract class FluentValidatorBase<TModel> : AbstractValidator<TModel>
{
    protected IAbpLazyServiceProvider LazyServiceProvider { get; }

    protected IStringLocalizerFactory StringLocalizerFactory => LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

    protected IStringLocalizer L
    {
        get
        {
            if (_localizer == null)
            {
                _localizer = CreateLocalizer();
            }

            return _localizer;
        }
    }

    protected LocalizableString LS(string name) => new(LocalizationResource, name);

    protected Type? LocalizationResource
    {
        get;
        set
        {
            field = value;
            _localizer = null;
        }
    } = typeof(OmniAgentResource);

    private IStringLocalizer? _localizer;

    protected FluentValidatorBase(IAbpLazyServiceProvider lazyServiceProvider)
    {
        LazyServiceProvider = lazyServiceProvider;
    }

    protected virtual IStringLocalizer CreateLocalizer()
    {
        if (LocalizationResource != null)
        {
            return StringLocalizerFactory.Create(LocalizationResource);
        }

        var localizer = StringLocalizerFactory.CreateDefaultOrNull();
        if (localizer == null)
        {
            throw new AbpException($"Set {nameof(LocalizationResource)} or define the default localization resource type (by configuring the {nameof(AbpLocalizationOptions)}.{nameof(AbpLocalizationOptions.DefaultResourceType)}) to be able to use the {nameof(L)} object!");
        }

        return localizer;
    }

    protected void AddExtraPropertyValidation()
    {
        var type = typeof(TModel);
        if (!typeof(IHasExtraProperties).IsAssignableFrom(type))
        {
            return;
        }

        RuleFor(t => ((IHasExtraProperties) t!).ExtraProperties)
            .SetValidator(
                new ExtraPropertyDictionaryValidator(LazyServiceProvider, ObjectExtensionManager.Instance.GetProperties(type))
            );
    }
}