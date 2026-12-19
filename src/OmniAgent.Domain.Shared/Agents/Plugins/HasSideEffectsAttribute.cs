using System;

namespace OmniAgent.Agents.Plugins;

[AttributeUsage(AttributeTargets.Method)]
public sealed class HasSideEffectsAttribute : Attribute
{
    public const string MetadataKey = "HasSideEffects";
}