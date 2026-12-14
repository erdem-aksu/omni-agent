using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using OmniAgent.Agents.Budget;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class TokenBudgetTests
{
    [Fact]
    public async Task Should_Report_Usage_And_Block_When_Budget_Is_Spent()
    {
        var budget = new FakeBudget();
        var builder = Kernel.CreateBuilder();
        builder.Services.AddKeyedSingleton<IChatCompletionService>("model", (_, _) => new FakeChat());
        BudgetedChatCompletionService.Decorate(
            builder.Services,
            inner => new BudgetedChatCompletionService(inner, budget, Guid.NewGuid(), "spent")
        );
        var chat = builder.Build().GetRequiredService<IChatCompletionService>();

        await chat.GetChatMessageContentsAsync(new ChatHistory("12345678"));
        budget.Reported.ShouldBe(3);

        budget.Available = false;
        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => chat.GetChatMessageContentsAsync(new ChatHistory("12345678"))
        );
        exception.Message.ShouldBe("spent");
    }

    private class FakeBudget : ITokenBudget
    {
        public bool Available { get; set; } = true;

        public long Reported { get; private set; }

        public Task<bool> IsAvailableAsync(Guid agentId) => Task.FromResult(Available);

        public Task ReportAsync(Guid agentId, long tokens)
        {
            Reported += tokens;

            return Task.CompletedTask;
        }
    }

    private class FakeChat : IChatCompletionService
    {
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ChatMessageContent>>([new ChatMessageContent(AuthorRole.Assistant, "abcd")]);

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}