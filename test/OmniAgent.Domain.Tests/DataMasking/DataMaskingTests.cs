using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace OmniAgent.DataMasking;

public class DataMaskingTests
{
    [Theory]
    [InlineData("key sk-abcdefghijklmnopqrstuvwx end", "key [REDACTED:secret] end")]
    [InlineData("Host=db;Password=hunter2;Port=5432", "Host=db;Password=[REDACTED:secret];Port=5432")]
    [InlineData("card 4111 1111 1111 1111.", "card 4111 1111 1111 1111.")]
    [InlineData("card 4111 1111 1111 1111", "card [REDACTED:card]")]
    [InlineData("order 4111 1111 1111 1112", "order 4111 1111 1111 1112")]
    [InlineData("iban GB82 WEST 1234 5698 7654 32", "iban [REDACTED:iban]")]
    [InlineData("id 10000000146", "id [REDACTED:nationalid]")]
    [InlineData("number 12345678901", "number 12345678901")]
    [InlineData("mail a@b.com", "mail a@b.com")]
    public void Should_Mask_Default_Categories(string input, string expected) =>
        SensitiveDataMasker.Mask(input, SensitiveDataMasker.DefaultCategories).ShouldBe(expected);

    [Fact]
    public void Should_Mask_Email_Only_When_Selected() =>
        SensitiveDataMasker.Mask("mail a@b.com", [SensitiveDataMasker.Email]).ShouldBe("mail [REDACTED:email]");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handler_Should_Mask_Request_Body_Only_When_Enabled(bool enabled)
    {
        const string secret = "sk-abcdefghijklmnopqrstuvwx";
        var image = $"data:image/png;base64,{new string('A', 300)}";
        var capture = new CaptureHandler();
        var handler = new DataMaskingHandler(Options.Create(new DataMaskingOptions { Enabled = enabled })) { InnerHandler = capture };
        var body = $$"""{"model":"m","messages":[{"role":"user","content":"use {{secret}}"}],"image":"{{image}}"}""";

        using var client = new HttpClient(handler);
        await client.PostAsync("https://example.com", new StringContent(body, Encoding.UTF8, "application/json"));

        var sent = JsonNode.Parse(capture.Body!)!;
        sent["messages"]![0]!["content"]!.GetValue<string>().ShouldBe(enabled ? "use [REDACTED:secret]" : $"use {secret}");
        sent["image"]!.GetValue<string>().ShouldBe(image);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}