using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public static class KernelFunctionSideEffectExtensions
{
    public static bool HasSideEffects(this KernelFunction function) =>
        function.Metadata.AdditionalProperties.TryGetValue(HasSideEffectsAttribute.MetadataKey, out var value)
        && value is true;
}