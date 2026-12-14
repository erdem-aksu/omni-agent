using System.Collections.Generic;
using OmniAgent.Validation;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ObjectExtending;

namespace OmniAgent.ObjectExtending;

public class ExtraPropertyDictionaryValidator : FluentValidatorBase<ExtraPropertyDictionary>
{
    public ExtraPropertyDictionaryValidator(
        IAbpLazyServiceProvider lazyServiceProvider,
        IEnumerable<ObjectExtensionPropertyInfo> propertyInfos) : base(lazyServiceProvider)
    {
        foreach (var propertyInfo in propertyInfos)
        {
            propertyInfo.GetValidation()?.Invoke(this, StringLocalizerFactory);
        }
    }
}