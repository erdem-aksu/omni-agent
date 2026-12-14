using System.IO;
using System.Text;
using OmniAgent.Agents;
using Shouldly;
using Xunit;

namespace OmniAgent.Triggers;

public class WebhookAndFileWatchTests
{
    [Fact]
    public void Should_Compute_Known_Hmac_Sha256_Vector()
    {
        var payload = Encoding.UTF8.GetBytes("The quick brown fox jumps over the lazy dog");

        var hex = WebhookSignatureValidator.ComputeHmacSha256Hex("key", payload);

        hex.ShouldBe("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8");
    }

    [Fact]
    public void Should_Validate_Hub_Signature_With_And_Without_Prefix()
    {
        var payload = Encoding.UTF8.GetBytes("{\"event\":\"push\"}");
        var hex = WebhookSignatureValidator.ComputeHmacSha256Hex("secret", payload);

        WebhookSignatureValidator.IsValidHubSignature("secret", payload, $"sha256={hex}").ShouldBeTrue();
        WebhookSignatureValidator.IsValidHubSignature("secret", payload, hex).ShouldBeTrue();
        WebhookSignatureValidator.IsValidHubSignature("secret", payload, hex.ToUpperInvariant()).ShouldBeTrue();
    }

    [Fact]
    public void Should_Reject_Invalid_Hub_Signatures()
    {
        var payload = Encoding.UTF8.GetBytes("{\"event\":\"push\"}");
        var hex = WebhookSignatureValidator.ComputeHmacSha256Hex("secret", payload);

        WebhookSignatureValidator.IsValidHubSignature("secret", Encoding.UTF8.GetBytes("tampered"), hex).ShouldBeFalse();
        WebhookSignatureValidator.IsValidHubSignature("wrong-secret", payload, hex).ShouldBeFalse();
        WebhookSignatureValidator.IsValidHubSignature("secret", payload, "not-hex").ShouldBeFalse();
        WebhookSignatureValidator.IsValidHubSignature("secret", payload, null).ShouldBeFalse();
    }

    [Fact]
    public void Should_Validate_Plain_Tokens()
    {
        WebhookSignatureValidator.IsValidToken("s3cr3t", "s3cr3t").ShouldBeTrue();
        WebhookSignatureValidator.IsValidToken("s3cr3t", "S3CR3T").ShouldBeFalse();
        WebhookSignatureValidator.IsValidToken("s3cr3t", "s3cr3t-longer").ShouldBeFalse();
        WebhookSignatureValidator.IsValidToken("s3cr3t", null).ShouldBeFalse();
        WebhookSignatureValidator.IsValidToken("", "anything").ShouldBeFalse();
    }

    [Theory]
    [InlineData("report.txt", null, true)]
    [InlineData("report.txt", "", true)]
    [InlineData("report.txt", "*.txt", true)]
    [InlineData("report.TXT", "*.txt", true)]
    [InlineData("report.log", "*.txt", false)]
    [InlineData("report.log", "*.txt;*.log", true)]
    [InlineData("report.md", "*.txt;*.log", false)]
    [InlineData("file1.txt", "file?.txt", true)]
    [InlineData("file12.txt", "file?.txt", false)]
    [InlineData("data.csv", "*", true)]
    public void Should_Match_File_Watch_Filters(string fileName, string? filter, bool expected)
    {
        var path = Path.Combine(Path.GetTempPath(), fileName);

        FileWatchTriggerMatcher.IsMatch(path, filter).ShouldBe(expected);
    }

    [Fact]
    public void Should_Not_Match_Empty_Path()
    {
        FileWatchTriggerMatcher.IsMatch(null, "*.txt").ShouldBeFalse();
        FileWatchTriggerMatcher.IsMatch("", "*.txt").ShouldBeFalse();
    }
}
