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