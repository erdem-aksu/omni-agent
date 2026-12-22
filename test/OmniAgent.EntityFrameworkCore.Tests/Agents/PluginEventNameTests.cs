using System;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class PluginEventNameTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private AgentPluginManager PluginManager => ServiceProvider.GetRequiredService<AgentPluginManager>();

    [Theory]
    [InlineData("AgentTaskReceived")]
    [InlineData("agenttaskreceived")]
    [InlineData("TelegramMessageReceived")]
    public void Plugin_Events_Should_Be_Reserved(string eventName) => PluginManager.IsPluginEventName(eventName).ShouldBeTrue();

    [Fact]
    public void Custom_Events_Should_Not_Be_Reserved() => PluginManager.IsPluginEventName("MyCustomEvent").ShouldBeFalse();

    [Theory]
    [InlineData("AgentTaskReceived", "AgentTaskReceived", "AgentMessaging")]
    [InlineData("agentmessagereceived", "AgentMessageReceived", "AgentMessaging")]
    [InlineData("CHATMESSAGERECEIVED", "ChatMessageReceived", "WebChat")]
    public void Find_event_should_return_the_declaring_plugin_and_event(string eventName, string expectedEventName, string expectedPluginName)
    {
        var found = PluginManager.FindEvent(eventName).ShouldNotBeNull();

        found.Plugin.Name.ShouldBe(expectedPluginName);
        found.Event.Name.ShouldBe(expectedEventName);
    }

    [Fact]
    public void Find_event_should_return_null_for_unknown_events() => PluginManager.FindEvent("MyCustomEvent").ShouldBeNull();

    [Theory]
    [InlineData("ChatMessageReceived", "chat")]
    [InlineData("AgentTaskReceived", "agent-task")]
    [InlineData("AgentMessageReceived", "agent-message")]
    public void Built_in_templates_should_be_declared_on_their_events(string eventName, string templateKey)
    {
        var agentId = Guid.NewGuid();

        var template = PluginManager.FindEvent(eventName).ShouldNotBeNull().Event.CreateBuiltInTemplate.ShouldNotBeNull().Invoke(agentId);

        template.Key.ShouldBe(templateKey);
        template.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(agentId);
    }
}