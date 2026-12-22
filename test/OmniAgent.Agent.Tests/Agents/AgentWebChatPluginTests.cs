using System;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentWebChatPluginTests
{
    [Fact]
    public async Task A_finished_turn_should_be_added_to_the_seeded_history_once()
    {
        var plugin = new AgentWebChatPlugin();
        var sessionId = Guid.NewGuid().ToString();

        plugin.AddToSeededHistory(sessionId, "first question", "first reply");
        plugin.AddToSeededHistory(sessionId, "first question", "first reply");
        plugin.AddToSeededHistory(sessionId, "second question", "second reply");

        (await plugin.GetSeededHistoryAsync(sessionId)).Select(x => x.Text).ShouldBe(
            ["User: first question", "Assistant: first reply", "User: second question", "Assistant: second reply"]
        );
    }
}