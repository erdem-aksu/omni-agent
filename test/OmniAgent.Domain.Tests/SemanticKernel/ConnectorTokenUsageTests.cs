using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel.ChatCompletion;
using OmniAgent.SemanticKernel.Anthropic;
using OmniAgent.SemanticKernel.OpenRouter;
using Shouldly;
using Xunit;

namespace OmniAgent.SemanticKernel;

public class ConnectorTokenUsageTests
{
    [Fact]
    public async Task Anthropic_Should_Report_Usage()
    {
        const string body = """
            {"id":"msg_1","type":"message","role":"assistant","model":"m","content":[{"type":"text","text":"hi"}],"stop_reason":"end_turn","usage":{"input_tokens":10,"output_tokens":5,"cache_creation_input_tokens":2,"cache_read_input_tokens":3}}
            """;
        var service = new AnthropicChatCompletionService("m", "key", CreateClient(body, "application/json"));

        var results = await service.GetChatMessageContentsAsync(CreateHistory());

        results[0].Metadata!["TotalTokenCount"].ShouldBe(20L);
    }

    [Fact]
    public async Task Anthropic_Should_Report_Usage_While_Streaming()
    {
        const string body = """
            event: message_start
            data: {"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"m","content":[],"usage":{"input_tokens":10,"output_tokens":1}}}

            event: content_block_delta
            data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"hi"}}

            event: message_delta
            data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"output_tokens":5}}

            event: message_stop
            data: {"type":"message_stop"}


            """;
        var service = new AnthropicChatCompletionService("m", "key", CreateClient(body, "text/event-stream"));
        var totals = new List<long>();

        await foreach (var chunk in service.GetStreamingChatMessageContentsAsync(CreateHistory()))
        {
            if (chunk.Metadata != null)
            {
                totals.Add((long) chunk.Metadata["TotalTokenCount"]!);
            }
        }

        totals.Max().ShouldBe(15L);
    }

    [Fact]
    public async Task OpenRouter_Should_Report_Usage()
    {
        const string body = """{"choices":[{"message":{"role":"assistant","content":"hi"}}],"usage":{"total_tokens":42}}""";
        var service = new OpenRouterChatCompletionService("m", "key", CreateClient(body, "application/json"));

        var results = await service.GetChatMessageContentsAsync(CreateHistory());

        results[0].Metadata!["TotalTokenCount"].ShouldBe(42L);
    }

    [Fact]
    public async Task OpenRouter_Should_Report_Usage_From_Final_Stream_Chunk()
    {
        const string body = """
            data: {"choices":[{"delta":{"role":"assistant","content":"hi"}}]}

            data: {"choices":[],"usage":{"total_tokens":42}}

            data: [DONE]

            """;
        var service = new OpenRouterChatCompletionService("m", "key", CreateClient(body, "text/event-stream"));
        long total = 0;

        await foreach (var chunk in service.GetStreamingChatMessageContentsAsync(CreateHistory()))
        {
            if (chunk.Metadata != null)
            {
                total = (long) chunk.Metadata["TotalTokenCount"]!;
            }
        }

        total.ShouldBe(42L);
    }

    private static ChatHistory CreateHistory()
    {
        var history = new ChatHistory();
        history.AddUserMessage("hello");

        return history;
    }

    private static HttpClient CreateClient(string body, string mediaType) => new(new StubHandler(body, mediaType));

    private sealed class StubHandler(string body, string mediaType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
    }
}