using System;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel;

public class ToolResultLimitFilter : IAutoFunctionInvocationFilter
{
    public const int MaxResultLength = 30000;

    public async Task OnAutoFunctionInvocationAsync(
        AutoFunctionInvocationContext context,
        Func<AutoFunctionInvocationContext, Task> next)
    {
        await next(context);

        if (context.Result.GetValue<object>() is not { } value)
        {
            return;
        }

        var result = FunctionCallsProcessor.ProcessFunctionResult(value);

        if (result.Length > MaxResultLength)
        {
            context.Result = new FunctionResult(
                context.Result,
                $"{result[..MaxResultLength]}\n\n[Output cut: showing the first {MaxResultLength} of {result.Length} characters. "
                + "Call the tool again with a narrower request to get the rest.]"
            );
        }
    }
}