using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using NSubstitute;
using OmniAgent.Agent.Agents;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class ToolAuditFilterTests
{
    private const string Secret = "sk-abcdefghijklmnopqrstuvwx";

    private readonly List<string> _logs = [];

    [Fact]
    public async Task Audit_entry_should_carry_masked_arguments_and_a_hash()
    {
        var kernel = CreateKernel();

        await kernel.InvokeAsync(
            "Tool",
            "Send",
            new KernelArguments { ["token"] = Secret, ["body"] = new string('x', 5000), ["to"] = "ops" }
        );

        var message = _logs.ShouldHaveSingleItem();
        message.ShouldStartWith($"{AgentLogAuditPrefix.Value} Tool Tool.Send succeeded in ");
        message.ShouldNotContain(Secret);
        message.ShouldContain("[REDACTED:secret]");
        message.ShouldContain("\"to\":\"ops\"");
        message.ShouldMatch(@"\(sha256 [0-9A-F]{16}\)");
        message.Length.ShouldBeLessThan(900);
    }

    [Fact]
    public async Task Same_arguments_should_give_the_same_hash_and_different_ones_should_not()
    {
        var kernel = CreateKernel();

        await kernel.InvokeAsync("Tool", "Send", new KernelArguments { ["to"] = "a", ["body"] = "", ["token"] = "" });
        await kernel.InvokeAsync("Tool", "Send", new KernelArguments { ["to"] = "a", ["body"] = "", ["token"] = "" });
        await kernel.InvokeAsync("Tool", "Send", new KernelArguments { ["to"] = "b", ["body"] = "", ["token"] = "" });

        string Hash(string message) => message[(message.LastIndexOf("sha256 ", StringComparison.Ordinal) + 7)..];

        Hash(_logs[0]).ShouldBe(Hash(_logs[1]));
        Hash(_logs[0]).ShouldNotBe(Hash(_logs[2]));
    }

    [Fact]
    public async Task Failed_call_should_be_audited_as_failed()
    {
        var kernel = CreateKernel(throwing: true);

        await Should.ThrowAsync<Exception>(() => kernel.InvokeAsync("Tool", "Send", new KernelArguments { ["to"] = "a", ["body"] = "", ["token"] = "" }));

        _logs.ShouldHaveSingleItem().ShouldContain("failed");
    }

    private Kernel CreateKernel(bool throwing = false)
    {
        var service = Substitute.For<IAgentLogAppService>();
        service.CreateAgentLogForClientAsync(Arg.Do<AgentLogUpsertDto>(x => _logs.Add(x.Message))).Returns(Task.CompletedTask);

        var kernel = new Kernel();
        kernel.ImportPluginFromFunctions(
            "Tool",
            [
                KernelFunctionFactory.CreateFromMethod(
                    (string? to, string? body, string? token) => throwing ? throw new InvalidOperationException("boom") : "ok",
                    "Send"
                )
            ]
        );
        kernel.FunctionInvocationFilters.Add(new ToolAuditFilter(service, Guid.NewGuid()));

        return kernel;
    }
}