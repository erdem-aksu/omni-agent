using System.Collections.Generic;
using Microsoft.Extensions.Localization;

namespace OmniAgent;

public class TestStringLocalizer<T> : IStringLocalizer<T>
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments] =>
        new(name, arguments.Length == 0 ? name : $"{name}: {string.Join(", ", arguments)}");

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}