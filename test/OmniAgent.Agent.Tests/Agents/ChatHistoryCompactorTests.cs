using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using NSubstitute;
using OmniAgent.Chats;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class ChatHistoryCompactorTests
{
    private const int Budget = 1000;

    private readonly ChatHistoryCompactor _compactor = new(NullLogger<ChatHistoryCompactor>.Instance);
    private readonly IChatCompletionService _chatService = Substitute.For<IChatCompletionService>();
    private readonly List<string> _requests = [];

    public ChatHistoryCompactorTests()
    {
        _chatService
            .GetChatMessageContentsAsync(Arg.Any<ChatHistory>(), Arg.Any<PromptExecutionSettings?>(), Arg.Any<Kernel?>(), Arg.Any<CancellationToken>())
            .Returns(
                call =>
                {
                    _requests.Add(call.Arg<ChatHistory>().Last().Content!);

                    return [new ChatMessageContent(AuthorRole.Assistant, $"summary {_requests.Count}")];
                }
            );
    }

    [Fact]
    public async Task History_within_the_budget_should_not_be_summarized()
    {
        (await CompactAsync(CreateHistory(8))).ShouldBeNull();

        _requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Long_history_should_keep_the_newest_messages_and_summarize_the_rest()
    {
        var history = CreateHistory(9);

        var result = (await CompactAsync(history)).ShouldNotBeNull();

        result.Summary.ShouldBe("summary 1");
        result.LastMessageId.ShouldBe(history[4].MessageId);
        result.Recent.ShouldBe(history.TakeLast(4));
    }

    [Fact]
    public async Task History_longer_than_one_request_should_be_summarized_in_parts_without_losing_messages()
    {
        var history = CreateHistory(24);

        var result = (await CompactAsync(history)).ShouldNotBeNull();

        _requests.Count.ShouldBe(4);
        result.Summary.ShouldBe("summary 4");
        _requests[1].ShouldContain("summary 1");

        foreach (var entry in history.SkipLast(4))
        {
            _requests.ShouldContain(x => x.Contains(entry.Text));
        }
    }

    [Fact]
    public async Task Failed_summary_should_keep_the_history()
    {
        _chatService
            .GetChatMessageContentsAsync(Arg.Any<ChatHistory>(), Arg.Any<PromptExecutionSettings?>(), Arg.Any<Kernel?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<ChatMessageContent>>(new InvalidOperationException("down")));

        (await CompactAsync(CreateHistory(9))).ShouldBeNull();
    }

    // Every entry is estimated at 100 tokens.
    private static List<ChatHistoryEntry> CreateHistory(int count) =>
        [
            .. Enumerable.Range(0, count)
                .Select(x => new ChatHistoryEntry(Guid.NewGuid(), $"User: {x};".PadRight(400, '.')))
        ];

    private Task<CompactedChatHistory?> CompactAsync(IReadOnlyList<ChatHistoryEntry> history)
    {
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton(_chatService);

        return _compactor.CompactAsync(history, 0, Budget, builder.Build(), CancellationToken.None);
    }
}