using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ChatToolActivityFilterTests
{
    private const string SessionId = "3a259ccc-4aab-1db8-2cf3-deb7a6b44883";

    [Fact]
    public async Task Tool_waiting_for_approval_is_reported_to_the_chat_before_the_decision()
    {
        var statuses = new List<string>();
        var webChat = Substitute.For<IAgentWebChatPlugin, IAgentKernelPlugin>();

        webChat.SendToolActivityAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(
                call =>
                {
                    statuses.Add(JsonDocument.Parse(call.ArgAt<string>(2)).RootElement.GetProperty("status").GetString()!);

                    return Task.FromResult("sent");
                }
            );

        var kernel = new Kernel();
        kernel.ImportPluginFromObject(new LogTool(), "Log");
        kernel.Data["Plugins"] = new List<IAgentKernelPlugin> { (IAgentKernelPlugin) webChat };

        var function = kernel.Plugins["Log"]["LogMessage"];
        ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(function));

        var gate = new NotifyingGate(() => statuses.Count);
        var chatFilter = new ChatToolActivityFilter();
        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(gate));

        using (ChatExecutionContext.BeginSession(SessionId))
        {
            var context = new AutoFunctionInvocationContext(
                kernel,
                function,
                new FunctionResult(function),
                new ChatHistory(),
                new ChatMessageContent(AuthorRole.Assistant, "x")
            )
            {
                Arguments = new KernelArguments { ["message"] = "hello" }
            };

            await chatFilter.OnAutoFunctionInvocationAsync(
                context,
                async c => await c.Function.InvokeAsync(c.Kernel, c.Arguments)
            );
        }

        gate.StatusesSeenWhileWaiting.ShouldBe(["awaiting_approval"]);
        statuses.ShouldBe(["awaiting_approval", "running", "success"]);
    }

    private sealed class NotifyingGate(Func<int> reportedCount) : IAgentApprovalGate
    {
        public List<string> StatusesSeenWhileWaiting { get; } = [];

        public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
            WaitAsync();

        public Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds) => WaitAsync();

        public async Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds)
        {
            await WaitAsync();

            return null;
        }

        private async Task WaitAsync()
        {
            await ChatApprovalNotifier.NotifyRequestedAsync();
            StatusesSeenWhileWaiting.AddRange(Enumerable.Repeat("awaiting_approval", reportedCount()));
            await ChatApprovalNotifier.NotifyDecidedAsync(true);
        }
    }

    private sealed class LogTool
    {
        [KernelFunction("LogMessage")]
        [Description("Logs a message")]
        public string LogMessage(string message) => message;
    }
}