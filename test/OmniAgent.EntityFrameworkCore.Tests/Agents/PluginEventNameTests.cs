using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class PluginEventNameTests : OmniAgentEntityFrameworkCoreTestBase
{
    private AgentPluginManager PluginManager => ServiceProvider.GetRequiredService<AgentPluginManager>();

    [Theory]
    [InlineData("AgentTaskReceived")]
    [InlineData("agenttaskreceived")]
    [InlineData("TelegramMessageReceived")]
    public void Plugin_Events_Should_Be_Reserved(string eventName) => PluginManager.IsPluginEventName(eventName).ShouldBeTrue();

    [Fact]
    public void Custom_Events_Should_Not_Be_Reserved() => PluginManager.IsPluginEventName("MyCustomEvent").ShouldBeFalse();
}