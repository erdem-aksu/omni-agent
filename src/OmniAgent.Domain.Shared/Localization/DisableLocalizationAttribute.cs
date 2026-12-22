using System;

namespace OmniAgent.Localization;

/// <summary>
/// Excludes an enum from the translation extractor, which otherwise adds a key for every enum value.
/// </summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class DisableLocalizationAttribute : Attribute;