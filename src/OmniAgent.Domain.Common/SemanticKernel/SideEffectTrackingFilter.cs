using System;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Tells the running automation that a tool which changes the outside world has completed.
/// </summary>
public class SideEffectTrackingFilter : IFunctionInvocationFilter
{
    public async Task OnFunctionInvocationAsync(
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, Task> next)
    {
        await next(context);

        if (context.Function.HasSideEffects())
        {
            AutomationRunContext.MarkSideEffect();
        }
    }
}