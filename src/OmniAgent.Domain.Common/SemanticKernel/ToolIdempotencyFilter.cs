using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Replays a tool call that already completed in this run instead of executing it again,
/// so a retried step does not repeat side effects that happened before.
/// It must be added before the approval filter, so a replayed call is not approved twice.
/// </summary>
public class ToolIdempotencyFilter : IFunctionInvocationFilter
{
    public async Task OnFunctionInvocationAsync(
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, Task> next)
    {
        if (!context.Function.HasSideEffects() || AutomationRunContext.Tracker is not { } tracker)
        {
            await next(context);

            return;
        }

        if (TryCreateKey(context.Function, context.Arguments) is not { } key)
        {
            await next(context);

            return;
        }

        var (result, reused, remembered) = await tracker.ExecuteSideEffectOnceAsync(
            key,
            async () =>
            {
                await next(context);

                return context.Result!;
            },
            context.CancellationToken
        );

        context.Result = result;

        if (reused)
        {
            AutomationRunContext.SetToolDecision(AutomationToolCallDecision.Reused);
        }
        else if (remembered)
        {
            AutomationRunContext.MarkSideEffectReplayable();
        }
    }

    private static string? TryCreateKey(KernelFunction function, KernelArguments? arguments)
    {
        var name = $"{function.PluginName ?? string.Empty}.{function.Name}";

        if (arguments == null || arguments.Count == 0)
        {
            return name;
        }

        try
        {
            var sorted = arguments
                .OrderBy(x => x.Key, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Value);

            return $"{name}\u001F{JsonSerializer.Serialize(sorted)}";
        }
        catch
        {
            // ignore
            return null;
        }
    }
}