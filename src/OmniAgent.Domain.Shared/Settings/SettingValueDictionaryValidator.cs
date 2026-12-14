using System.Collections.Generic;
using FluentValidation;
using Volo.Abp.Settings;

namespace OmniAgent.Settings;

public class SettingValueDictionaryValidator : AbstractValidator<SettingValueDictionary>
{
    public SettingValueDictionaryValidator(IEnumerable<SettingDefinition> settings)
    {
        foreach (var setting in settings)
        {
            setting.GetValidation()?.Invoke(this);
        }
    }
}