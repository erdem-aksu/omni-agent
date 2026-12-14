using System;
using OmniAgent.Localization;
using Volo.Abp.Localization;

namespace OmniAgent.Settings;

public class SettingGroupDefinition : IEquatable<SettingGroupDefinition>
{
    public string Name { get; }

    public ILocalizableString? DisplayName { get; }

    public SettingGroupDefinition(string name, ILocalizableString? displayName = null)
    {
        Name = name;
        DisplayName = displayName ?? LocalizableString.Create<OmniAgentResource>($"SettingGroup:{Name}");
    }

    public bool Equals(SettingGroupDefinition? other)
    {
        return string.Equals(Name, other?.Name, StringComparison.OrdinalIgnoreCase);
    }
}