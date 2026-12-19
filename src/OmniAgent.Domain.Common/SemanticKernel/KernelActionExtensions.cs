using System.Diagnostics.CodeAnalysis;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel;

public static class KernelActionExtensions
{
    public static bool TryGetAction(this Kernel kernel, string action, [NotNullWhen(true)] out KernelFunction? function)
    {
        var parts = action.Split("-", 2);

        return parts.Length > 1
            ? kernel.Plugins.TryGetFunction(parts[0], parts[1], out function)
            : kernel.Plugins.TryGetFunction(null, action, out function);
    }
}