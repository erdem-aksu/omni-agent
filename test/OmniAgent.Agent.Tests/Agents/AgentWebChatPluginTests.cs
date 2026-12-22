using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using Xunit;

namespace OmniAgent.Agents;

public class AgentWebChatPluginTests
{
    [Fact]
    public async Task A_message_past_the_waiting_limit_should_still_start_a_run()
    {
        await using var connection = new HubConnectionBuilder().WithUrl("http://localhost/hub").Build();
        var plugin = new AgentWebChatPlugin();
        var publisher = Substitute.For<IAgentEventPublisher>();
        var running = new TaskCompletionSource<List<Dictionary<string, object?>>>();
        publisher.PublishEventWithResponseAsync(default!, default!, default).ReturnsForAnyArgs(running.Task);

        await plugin.StartListeningAsync(new AgentHubEventPublisher(connection), CancellationToken.None);

        for (var i = 0; i < 10; i++)
        {
            await plugin.PublishChatMessageAsync(publisher, Guid.NewGuid().ToString(), "running", null);
        }

        await plugin.PublishChatMessageAsync(publisher, Guid.NewGuid().ToString(), "one more", null);

        await publisher.Received(1).PublishEventAsync(
            "ChatMessageReceived",
            Arg.Is<Dictionary<string, string?>>(x => x["MessageText"] == "one more"),
            Arg.Any<CancellationToken>()
        );

        running.SetResult([]);
        await plugin.StopListeningAsync(CancellationToken.None);
    }
}