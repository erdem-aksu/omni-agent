using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class BrowserPluginTests
{
    [Theory]
    [InlineData("https://example.com/page", true)]
    [InlineData("http://sub.example.com/page", true)]
    [InlineData("https://evil-example.com/page", false)]
    [InlineData("https://example.com.evil.com/page", false)]
    [InlineData("https://other.com/page", false)]
    [InlineData("ftp://example.com/file", false)]
    [InlineData("not-a-url", false)]
    public void Should_Enforce_Allowed_Domains(string url, bool expected)
    {
        AgentBrowserPlugin.IsDomainAllowed(url, ["example.com"]).ShouldBe(expected);
    }

    [Fact]
    public void Should_Deny_Any_Http_Domain_When_None_Configured()
    {
        AgentBrowserPlugin.IsDomainAllowed("https://anything.example.org", []).ShouldBeFalse();
        AgentBrowserPlugin.IsDomainAllowed("ftp://anything.example.org", []).ShouldBeFalse();
    }

    [Theory]
    [InlineData("https://93.184.215.14/script.js", false, true)]
    [InlineData("http://169.254.169.254/latest/meta-data", false, false)]
    [InlineData("http://192.168.1.10/admin", false, false)]
    [InlineData("http://localhost:8080/", false, false)]
    [InlineData("file:///etc/passwd", false, false)]
    [InlineData("data:text/plain;base64,AAAA", false, true)]
    [InlineData("https://93.184.215.14/", true, false)]
    public async Task Should_Validate_Subresource_And_Navigation_Requests(string url, bool isMainFrameNavigation, bool expected)
    {
        var allowed = await AgentBrowserPlugin.IsRequestAllowedAsync(url, isMainFrameNavigation, ["example.com"], []);

        allowed.ShouldBe(expected);
    }

    [Fact]
    public async Task Should_Allow_Configured_Private_Host_For_Allowed_Domain_Navigation()
    {
        var allowed = await AgentBrowserPlugin.IsRequestAllowedAsync("http://localhost:8080/", true, ["localhost"], ["localhost:8080"]);

        allowed.ShouldBeTrue();
    }
}

public class BrowserPluginBootTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    [Fact]
    public void Should_Discover_Browser_Plugin()
    {
        var pluginManager = ServiceProvider.GetRequiredService<AgentPluginManager>();

        pluginManager.GetPluginDefinition("Browser")!.PluginType.ShouldBe(typeof(IAgentBrowserPlugin));
    }
}