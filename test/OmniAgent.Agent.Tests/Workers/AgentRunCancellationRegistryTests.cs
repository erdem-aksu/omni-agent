using System;
using System.Threading;
using Shouldly;
using Xunit;

namespace OmniAgent.Workers;

public class AgentRunCancellationRegistryTests
{
    private readonly AgentRunCancellationRegistry _registry = new();

    [Fact]
    public void Cancelling_a_run_should_cancel_its_registered_token()
    {
        var runId = Guid.NewGuid();
        var token = _registry.Register(runId, CancellationToken.None);

        _registry.Cancel(runId);

        token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void Cancelling_all_runs_should_cancel_every_registered_token()
    {
        var first = _registry.Register(Guid.NewGuid(), CancellationToken.None);
        var second = _registry.Register(Guid.NewGuid(), CancellationToken.None);

        _registry.Cancel(null);

        first.IsCancellationRequested.ShouldBeTrue();
        second.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void A_run_should_be_cancelled_when_the_invocation_token_is_cancelled()
    {
        var runId = Guid.NewGuid();
        using var invocation = new CancellationTokenSource();
        var token = _registry.Register(runId, invocation.Token);

        invocation.Cancel();

        token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void An_unregistered_run_should_no_longer_be_cancelled()
    {
        var runId = Guid.NewGuid();
        var token = _registry.Register(runId, CancellationToken.None);

        _registry.Unregister(runId);
        _registry.Cancel(runId);

        token.IsCancellationRequested.ShouldBeFalse();
    }
}