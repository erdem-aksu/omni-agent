using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using NSubstitute;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Plugins.Providers;
using OmniAgent.Chats;
using OmniAgent.SemanticKernel;
using Shouldly;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationStepExecutorTests
{
    private readonly List<string> _calls = [];
    private readonly List<string> _logs = [];
    private readonly IAgentApprovalGate _gate = Substitute.For<IAgentApprovalGate>();

    [Fact]
    public async Task Direct_step_that_needs_approval_should_not_run_when_rejected()
    {
        _gate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromException(new ArgumentException("rejected")));

        var result = await ExecuteAsync(requiresApproval: true);

        result.Success.ShouldBeFalse();
        _calls.ShouldBeEmpty();
        await _gate.Received(1).EnsureApprovedAsync(
            Arg.Is<string>(x => x.Contains("Local.Wipe") && x.Contains("everything")),
            "Local",
            Arg.Any<int>()
        );
    }

    [Fact]
    public async Task Direct_step_that_needs_approval_should_run_once_approved()
    {
        _gate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns(Task.CompletedTask);

        var result = await ExecuteAsync(requiresApproval: true);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["everything"]);
    }

    [Fact]
    public async Task Direct_step_without_approval_requirement_should_run_without_asking_and_be_audited()
    {
        var automationId = Guid.NewGuid();

        var result = await ExecuteAsync(requiresApproval: false, automationId);

        result.Success.ShouldBeTrue();
        _calls.ShouldBe(["everything"]);
        await _gate.DidNotReceive().EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>());
        _logs.ShouldHaveSingleItem().ShouldContain($"automation {automationId}");
    }

    [Fact]
    public async Task Direct_step_with_unknown_action_should_fail()
    {
        var kernel = new Kernel();
        var step = new AutomationStepDto { Order = 1, Name = "Step", Action = "Nope-Missing" };

        var result = await CreateExecutor()
            .ExecuteDirectToolAsync(step, CreateContext(kernel, Guid.NewGuid()), CancellationToken.None);

        result.Success.ShouldBeFalse();
    }

    [Theory]
    [InlineData("TelegramMessageReceived", ChatCallerSessionIds.ExternalChannel)]
    [InlineData("ChatMessageReceived", "session-1")]
    [InlineData(null, "")]
    public async Task Direct_step_should_report_external_channel_turns_to_the_hub(string? eventName, string expectedSessionId)
    {
        var kernel = new Kernel();
        var callerSessionIds = new List<string>();
        var function = KernelFunctionFactory.CreateFromMethod(
            () => callerSessionIds.Add(ChatExecutionContext.CallerSessionId),
            "Probe"
        );
        kernel.ImportPluginFromFunctions("Local", [function]);

        var context = CreateContext(kernel, Guid.NewGuid());

        if (eventName != null)
        {
            context.GlobalContext["EventName"] = eventName;
            context.GlobalContext["EventData"] = new Dictionary<string, string?> { ["SessionId"] = "session-1" };
        }

        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "Probe",
            Action = "Local-Probe",
            ExecutionType = AutomationStepExecutionType.Direct
        };

        var result = await CreateExecutor().ExecuteDirectToolAsync(step, context, CancellationToken.None);

        result.Success.ShouldBeTrue();
        callerSessionIds.ShouldBe([expectedSessionId]);
        ChatExecutionContext.Current.ShouldBeNull();
    }

    [Fact]
    public async Task Image_attachment_should_reach_the_model_as_image_content()
    {
        var chat = await ExecuteAttachmentAsync("image/png", "Image", [1, 2, 3]);

        var userMessage = chat.History!.First(x => x.Role == AuthorRole.User);
        userMessage.Items.OfType<ImageContent>().ShouldHaveSingleItem().MimeType.ShouldBe("image/png");
    }

    [Fact]
    public async Task A_transient_provider_error_should_be_retried()
    {
        var chat = await ExecuteAttachmentAsync(new Dictionary<string, string?> { ["MessageText"] = "hi" }, transientFailures: 1);

        chat.Requests.ShouldBe(2);
    }

    [Fact]
    public async Task Image_rejected_by_the_model_should_be_replaced_with_a_notice_and_retried_once()
    {
        var chat = await ExecuteAttachmentAsync(
            new Dictionary<string, string?>
            {
                ["MessageText"] = "what is this",
                ["AttachmentData"] = "data:image/png;base64,AQID",
                ["AttachmentName"] = "photo.png"
            },
            acceptsImages: false
        );

        chat.Requests.ShouldBe(2);
        var userMessage = chat.History!.Last(x => x.Role == AuthorRole.User);
        userMessage.Items.OfType<ImageContent>().ShouldBeEmpty();
        userMessage.Items.OfType<TextContent>().ShouldContain(x => x.Text!.Contains("could not be viewed"));
        userMessage.Content!.ShouldContain("what is this");
    }

    [Fact]
    public async Task Text_attachment_should_reach_the_model_as_untrusted_text()
    {
        var chat = await ExecuteAttachmentAsync("text/plain", "File", Encoding.UTF8.GetBytes("hello from a file"));

        var userMessage = chat.History!.First(x => x.Role == AuthorRole.User);
        var attachmentText = userMessage.Items.OfType<TextContent>().Single(x => x.Text!.Contains("hello from a file"));
        attachmentText.Text!.ShouldContain("untrusted external content");
    }

    [Fact]
    public async Task Pdf_attachment_should_reach_the_model_as_untrusted_text()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText("hello from a pdf", 12, new PdfPoint(50, 700), font);

        var chat = await ExecuteAttachmentAsync("application/pdf", "File", builder.Build());

        var userMessage = chat.History!.First(x => x.Role == AuthorRole.User);
        var attachmentText = userMessage.Items.OfType<TextContent>().Single(x => x.Text!.Contains("hello from a pdf"));
        attachmentText.Text!.ShouldContain("untrusted external content");
    }

    [Fact]
    public async Task Every_attachment_should_reach_the_model_in_one_message()
    {
        var chat = await ExecuteAttachmentAsync(
            new Dictionary<string, string?>
            {
                ["MessageText"] = "compare these",
                ["AttachmentData"] = "data:image/png;base64,AQID",
                ["AttachmentName"] = "one.png",
                ["AttachmentData2"] = $"data:text/plain;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes("second file"))}",
                ["AttachmentName2"] = "two.txt",
                ["AttachmentData3"] = "data:image/jpeg;base64,AQID",
                ["AttachmentName3"] = "three.jpg"
            }
        );

        var userMessage = chat.History!.Where(x => x.Role == AuthorRole.User).ShouldHaveSingleItem();
        userMessage.Content!.ShouldContain("compare these");
        userMessage.Items.OfType<ImageContent>().Select(x => x.MimeType).ShouldBe(["image/png", "image/jpeg"]);
        userMessage.Items.OfType<TextContent>().ShouldContain(x => x.Text!.Contains("'two.txt'") && x.Text.Contains("second file"));
    }

    [Fact]
    public async Task Chat_reply_should_show_typing_and_be_added_to_the_seeded_history()
    {
        var webChat = Substitute.For<IAgentWebChatPlugin, IAgentKernelPlugin>();
        webChat.GetSeededHistoryAsync("session-1").Returns([]);
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(new CapturingChatCompletionService());
        var kernel = builder.Build();
        kernel.Data["Plugins"] = new List<IAgentKernelPlugin> { (IAgentKernelPlugin) webChat };
        var context = CreateContext(kernel, Guid.NewGuid());
        context.Agent = new AgentDto { Name = "Bot", ModelConfig = new AgentModelConfigDto() };
        context.GlobalContext["EventName"] = "ChatMessageReceived";
        context.GlobalContext["EventData"] = new Dictionary<string, string?>
        {
            ["SessionId"] = "session-1",
            ["MessageText"] = "question"
        };

        var result = await CreateExecutor().ExecuteAIAssistedStepAsync(
            new AutomationStepDto
            {
                Order = 1,
                Name = "Chat",
                ExecutionType = AutomationStepExecutionType.AIAssisted
            },
            context
        );

        result.Success.ShouldBeTrue(result.ErrorMessage);
        await webChat.Received(1).SendTypingIndicatorAsync("session-1");
        webChat.Received(1).AddToSeededHistory("session-1", "question", "done");
        await webChat.DidNotReceive().SaveHistorySummaryAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid>());
    }

    [Fact]
    public async Task Chat_reply_should_save_a_long_history_summary_once_when_the_run_finishes()
    {
        var webChat = Substitute.For<IAgentWebChatPlugin, IAgentKernelPlugin>();
        webChat.GetSeededHistoryAsync("session-1").Returns(
            [.. Enumerable.Range(0, 9).Select(x => new ChatHistoryEntry(Guid.NewGuid(), $"User: {x};".PadRight(400, '.')))]
        );
        var chat = new CapturingChatCompletionService();
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(chat);
        var kernel = builder.Build();
        kernel.Data["Plugins"] = new List<IAgentKernelPlugin> { (IAgentKernelPlugin) webChat };
        var context = CreateContext(kernel, Guid.NewGuid());
        context.Agent = new AgentDto { Name = "Bot", ModelConfig = new AgentModelConfigDto { MaxInputTokens = 1000 } };
        context.GlobalContext["EventName"] = "ChatMessageReceived";
        context.GlobalContext["EventData"] = new Dictionary<string, string?>
        {
            ["SessionId"] = "session-1",
            ["MessageText"] = "question"
        };

        var result = await CreateExecutor().ExecuteAIAssistedStepAsync(
            new AutomationStepDto
            {
                Order = 1,
                Name = "Chat",
                ExecutionType = AutomationStepExecutionType.AIAssisted
            },
            context
        );

        result.Success.ShouldBeTrue(result.ErrorMessage);
        await webChat.Received(1).SaveHistorySummaryAsync("session-1", Arg.Any<string>(), Arg.Any<Guid>());
        chat.Requests.ShouldBe(2);
    }

    private Task<CapturingChatCompletionService> ExecuteAttachmentAsync(
        string mimeType,
        string contentType,
        byte[] content) =>
        ExecuteAttachmentAsync(
            new Dictionary<string, string?>
            {
                ["AttachmentData"] = $"data:{mimeType};base64,{Convert.ToBase64String(content)}",
                ["AttachmentName"] = "file",
                ["AttachmentContentType"] = contentType
            }
        );

    private async Task<CapturingChatCompletionService> ExecuteAttachmentAsync(
        Dictionary<string, string?> eventData,
        bool acceptsImages = true,
        int transientFailures = 0)
    {
        var chat = new CapturingChatCompletionService(acceptsImages, transientFailures);
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(chat);
        var kernel = builder.Build();
        var context = CreateContext(kernel, Guid.NewGuid());
        context.Agent = new AgentDto { Name = "Bot", ModelConfig = new AgentModelConfigDto() };
        context.GlobalContext["EventData"] = eventData;

        var result = await CreateExecutor().ExecuteAIAssistedStepAsync(
            new AutomationStepDto
            {
                Order = 1,
                Name = "Chat",
                ExecutionType = AutomationStepExecutionType.AIAssisted
            },
            context
        );

        result.Success.ShouldBeTrue();

        return chat;
    }

    private async Task<StepExecutionResult> ExecuteAsync(bool requiresApproval, Guid? automationId = null)
    {
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod((string target) => _calls.Add(target), "Wipe");
        var plugin = kernel.ImportPluginFromFunctions("Local", [function]);

        if (requiresApproval)
        {
            ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(plugin["Wipe"]));
        }

        kernel.FunctionInvocationFilters.Add(new ToolApprovalFilter(_gate));
        kernel.FunctionInvocationFilters.Add(new ToolAuditFilter(CreateLogService(), Guid.NewGuid()));

        var step = new AutomationStepDto
        {
            Order = 1,
            Name = "Wipe",
            Action = "Local-Wipe",
            ExecutionType = AutomationStepExecutionType.Direct,
            Parameters = [new AutomationStepParameterDto("target", "everything")]
        };

        return await CreateExecutor()
            .ExecuteDirectToolAsync(step, CreateContext(kernel, automationId ?? Guid.NewGuid()), CancellationToken.None);
    }

    private static AutomationStepExecutor CreateExecutor()
    {
        var services = new ServiceCollection().AddTransient<AgentTelegramPluginDefinitionProvider>();
        var options = new AgentPluginOptions();
        options.DefinitionProviders.Add<AgentTelegramPluginDefinitionProvider>();

        return new AutomationStepExecutor(
            new AutomationStepPromptBuilder(),
            [],
            new AgentPluginManager(
                Options.Create(options),
                services.BuildServiceProvider(),
                Substitute.For<IStringEncryptionService>()
            ),
            new ChatHistoryCompactor(NullLogger<ChatHistoryCompactor>.Instance)
        );
    }

    private static AutomationExecutionContext CreateContext(Kernel kernel, Guid automationId) =>
        new()
        {
            Kernel = kernel,
            Automation = new AutomationDto { Id = automationId }
        };

    private IAgentLogAppService CreateLogService()
    {
        var service = Substitute.For<IAgentLogAppService>();
        service.CreateAgentLogForClientAsync(Arg.Do<AgentLogUpsertDto>(x => _logs.Add(x.Message))).Returns(Task.CompletedTask);

        return service;
    }

    private sealed class CapturingChatCompletionService(bool acceptsImages = true, int transientFailures = 0) : IChatCompletionService
    {
        public ChatHistory? History { get; private set; }

        public int Requests { get; private set; }

        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            Capture(chatHistory);

            return Task.FromResult<IReadOnlyList<ChatMessageContent>>(
                [new ChatMessageContent(AuthorRole.Assistant, "done")]
            );
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            Capture(chatHistory);

            return new[] { new StreamingChatMessageContent(AuthorRole.Assistant, "done") }.ToAsyncEnumerable();
        }

        private void Capture(ChatHistory chatHistory)
        {
            Requests++;
            History = chatHistory;

            if (Requests <= transientFailures)
            {
                throw new HttpOperationException(HttpStatusCode.BadGateway, null, "Service request failed. Status: 502 (Bad Gateway)", null);
            }

            if (!acceptsImages && chatHistory.Any(message => message.Items.OfType<ImageContent>().Any()))
            {
                throw new HttpOperationException(HttpStatusCode.BadRequest, null, "Image input is not supported.", null);
            }
        }
    }
}