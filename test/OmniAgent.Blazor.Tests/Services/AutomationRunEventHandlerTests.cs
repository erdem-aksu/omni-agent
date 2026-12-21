using System;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents;
using Xunit;

namespace OmniAgent.Services;

public class AutomationRunEventHandlerTests
{
    private readonly IAutomationRunCanceller _canceller = Substitute.For<IAutomationRunCanceller>();
    private readonly AutomationRunEventHandler _handler;

    public AutomationRunEventHandlerTests()
    {
        _handler = new AutomationRunEventHandler(_canceller);
    }

    [Fact]
    public async Task Cancel_Should_Cancel_The_Requested_Server_Run()
    {
        var runId = Guid.NewGuid();

        await _handler.HandleEventAsync(new AutomationRunCancelEventData { AutomationRunId = runId });

        await _canceller.Received(1).CancelRunAsync(runId);
    }
}