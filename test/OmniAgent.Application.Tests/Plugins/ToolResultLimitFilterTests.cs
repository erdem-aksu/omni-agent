using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ToolResultLimitFilterTests
{
    [Fact]
    public async Task Long_Result_Should_Be_Cut_With_A_Note()
    {
        var result = await InvokeAsync(new string('x', ToolResultLimitFilter.MaxResultLength + 500));

        result.ShouldStartWith(new string('x', ToolResultLimitFilter.MaxResultLength));
        result.ShouldContain($"of {ToolResultLimitFilter.MaxResultLength + 500} characters");
        result.Length.ShouldBeLessThan(ToolResultLimitFilter.MaxResultLength + 300);
    }

    [Fact]
    public async Task Short_Result_Should_Stay_As_It_Is() =>
        (await InvokeAsync("small")).ShouldBe("small");

    private static async Task<string> InvokeAsync(string output)
    {
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod(() => output, "Read");
        var context = new AutoFunctionInvocationContext(
            kernel,
            function,
            new FunctionResult(function),
            new ChatHistory(),
            new ChatMessageContent(AuthorRole.Assistant, string.Empty)
        )
        {
            Arguments = new KernelArguments()
        };

        await new ToolResultLimitFilter().OnAutoFunctionInvocationAsync(
            context,
            async ctx => ctx.Result = await ctx.Function.InvokeAsync(ctx.Kernel, ctx.Arguments)
        );

        return FunctionCallsProcessor.ProcessFunctionResult(context.Result.GetValue<object>()!);
    }
}