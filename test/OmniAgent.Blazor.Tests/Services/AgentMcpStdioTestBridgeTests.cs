using System;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Services;
using Shouldly;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Services;

public class AgentMcpStdioTestBridgeTests
{
    [Fact]
    public async Task The_answer_to_a_request_should_complete_the_waiting_test()
    {
        var eventBus = Substitute.For<IDistributedEventBus>();
        AgentMcpStdioTestRequestEto? request = null;
        eventBus
            .PublishAsync(Arg.Do<AgentMcpStdioTestRequestEto>(x => request = x), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(Task.CompletedTask);
        var bridge = new AgentMcpStdioTestBridge(eventBus);
        var expected = new McpServerTestResultDto { CheckedAt = DateTime.UtcNow };

        var testTask = bridge.TestAsync(Guid.NewGuid(), new McpStdioTestDto { Name = "mcp", CommandLine = "cmd" });

        request.ShouldNotBeNull();
        await bridge.HandleEventAsync(new AgentMcpStdioTestResponseEto { RequestId = request!.RequestId, Result = expected });

        (await testTask).ShouldBeSameAs(expected);
    }
}