using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Localization;
using OmniAgent.Services;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentHubAutomationStepDispatcherTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly IAutomationTargetAccessChecker _accessChecker = Substitute.For<IAutomationTargetAccessChecker>();
    private readonly IRepository<Agent, Guid> _agentRepository = Substitute.For<IRepository<Agent, Guid>>();
    private readonly ISingleClientProxy _proxy = Substitute.For<ISingleClientProxy>();
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly AgentHubAutomationStepDispatcher _dispatcher;
    private readonly Agent _target = new(Guid.NewGuid()) { Name = "Target", UserId = Guid.NewGuid() };

    public AgentHubAutomationStepDispatcherTests()
    {
        var hubContext = Substitute.For<IHubContext<AgentHub>>();
        hubContext.Clients.Returns(new SingleAgentHubClients(_proxy));

        _agentRepository.GetAsync(_target.Id).Returns(_target);

        _dispatcher = new AgentHubAutomationStepDispatcher(
            hubContext,
            _connectionManager,
            _accessChecker,
            _agentRepository,
            new AgentChatService(
                hubContext,
                _connectionManager,
                _eventBus,
                new AgentChatStreamBatcher(_eventBus),
                new AgentActivityRegistry(),
                new AutomationDispatchSignal(),
                Substitute.For<IServiceScopeFactory>(),
                Substitute.For<ILogger<AgentChatService>>()
            ),
            new TestStringLocalizer<OmniAgentResource>(),
            Substitute.For<ILogger<AgentHubAutomationStepDispatcher>>()
        );
    }

    [Fact]
    public async Task Dispatch_should_report_an_offline_target_without_invoking_the_agent()
    {
        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), CreateDispatch());

        result.Status.ShouldBe(AutomationStepDispatchStatus.TargetOffline);
        await _proxy.DidNotReceive().InvokeCoreAsync<AgentStepDispatchResultDto>(
            Arg.Any<string>(),
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Dispatch_should_invoke_the_step_on_the_target_connection_and_map_the_result()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var dispatch = CreateDispatch();
        var expected = new AgentStepDispatchResultDto
        {
            RunId = dispatch.RunId,
            Success = true,
            Status = AgentRunStatus.Completed,
            Result = "done"
        };
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(expected);

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch);

        result.Status.ShouldBe(AutomationStepDispatchStatus.Completed);
        result.StepResult.ShouldBeSameAs(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dispatch_of_a_chat_step_should_report_chatting_until_the_step_is_finished(bool busy)
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var dispatch = CreateDispatch();
        dispatch.ChatSessionId = Guid.NewGuid();
        var states = new List<AgentActivityState>();
        await _eventBus.PublishAsync(
            Arg.Do<AgentActivityChangedEto>(
                x =>
                {
                    x.Activity.ChatSessionId.ShouldBe(dispatch.ChatSessionId);
                    states.Add(x.Activity.State);
                }
            ),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AgentStepDispatchResultDto { RunId = dispatch.RunId, Success = !busy, Busy = busy });

        await _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch);

        states.ShouldBe(busy ? [AgentActivityState.Chatting] : [AgentActivityState.Chatting, AgentActivityState.Idle]);
    }

    [Fact]
    public async Task Dispatch_of_a_chat_step_should_report_idle_when_the_agent_connection_is_lost()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var dispatch = CreateDispatch();
        dispatch.ChatSessionId = Guid.NewGuid();
        var states = new List<AgentActivityState>();
        await _eventBus.PublishAsync(
            Arg.Do<AgentActivityChangedEto>(x => states.Add(x.Activity.State)),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException<AgentStepDispatchResultDto>(new IOException("connection lost")));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch);

        result.Status.ShouldBe(AutomationStepDispatchStatus.TargetOffline);
        states.ShouldBe([AgentActivityState.Chatting, AgentActivityState.Idle]);
    }

    [Fact]
    public async Task Dispatch_of_a_chat_step_should_report_idle_when_the_host_stops()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        using var stopping = new CancellationTokenSource();
        var dispatch = CreateDispatch();
        dispatch.ChatSessionId = Guid.NewGuid();
        var states = new List<AgentActivityState>();
        await _eventBus.PublishAsync(
            Arg.Do<AgentActivityChangedEto>(x => states.Add(x.Activity.State)),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                async call =>
                {
                    await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());

                    return new AgentStepDispatchResultDto();
                }
            );

        var invocation = _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch, stopping.Token);
        await stopping.CancelAsync();
        await invocation;

        states.ShouldBe([AgentActivityState.Chatting, AgentActivityState.Idle]);
    }

    [Fact]
    public async Task Dispatch_should_cancel_the_target_run_when_the_invocation_fails()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var dispatch = CreateDispatch();
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException<AgentStepDispatchResultDto>(new HubException("invocation failed")));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch);

        result.Status.ShouldBe(AutomationStepDispatchStatus.Failed);
        await _proxy.Received(1).SendCoreAsync(
            "CancelAgentRuns",
            Arg.Is<object?[]>(arguments => arguments.Length == 1 && (Guid?) arguments[0] == dispatch.RunId),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Dispatch_should_wait_for_the_longest_allowed_step_timeout()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var dispatch = CreateDispatch();
        dispatch.TimeoutSeconds = AgentRunLimits.MaxStepTimeoutSeconds;
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException<AgentStepDispatchResultDto>(new OperationCanceledException()));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), dispatch);

        result.ErrorMessage.ShouldBe($"ExecuteStepTimedOut: {_target.Name}, {AgentRunLimits.MaxStepTimeoutSeconds}");
    }

    [Fact]
    public async Task Dispatch_should_redeliver_the_step_without_cancelling_it_when_the_connection_is_lost()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException<AgentStepDispatchResultDto>(new IOException("connection lost")));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), CreateDispatch());

        result.Status.ShouldBe(AutomationStepDispatchStatus.TargetOffline);
        await _proxy.DidNotReceive().SendCoreAsync(
            "CancelAgentRuns",
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Dispatch_should_redeliver_the_step_without_cancelling_it_when_the_host_stops()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        using var stopping = new CancellationTokenSource();
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                async call =>
                {
                    await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());

                    return new AgentStepDispatchResultDto();
                }
            );

        var dispatch = _dispatcher.DispatchAsync(Guid.NewGuid(), CreateDispatch(), stopping.Token);
        await stopping.CancelAsync();
        var result = await dispatch;

        result.Status.ShouldBe(AutomationStepDispatchStatus.TargetOffline);
        await _proxy.DidNotReceive().SendCoreAsync(
            "CancelAgentRuns",
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Dispatch_should_map_a_busy_agent_to_busy()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        _proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                "ExecuteStep",
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(AgentStepDispatchResultDto.CreateBusy(Guid.NewGuid(), "busy"));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), CreateDispatch());

        result.Status.ShouldBe(AutomationStepDispatchStatus.Busy);
    }

    [Fact]
    public async Task Dispatch_should_fail_when_the_target_is_not_shared()
    {
        _accessChecker.CheckAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>())
            .Returns(Task.FromException(new UserFriendlyException("DelegateTargetNotShared")));

        var result = await _dispatcher.DispatchAsync(Guid.NewGuid(), CreateDispatch());

        result.Status.ShouldBe(AutomationStepDispatchStatus.Failed);
        result.ErrorMessage.ShouldBe("DelegateTargetNotShared");
    }

    [Fact]
    public async Task Cancel_should_send_every_agent_run_id_to_the_target_connection()
    {
        _connectionManager.AddConnection(ConnectionId, _target.Id, _target.UserId);
        var runIds = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        await _dispatcher.CancelAsync(_target.Id, runIds);

        await _proxy.Received(3).SendCoreAsync(
            "CancelAgentRuns",
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>()
        );
        await _proxy.Received(1).SendCoreAsync(
            "CancelAgentRuns",
            Arg.Is<object?[]>(arguments => arguments.Length == 1 && (Guid?) arguments[0] == runIds[0]),
            Arg.Any<CancellationToken>()
        );
    }

    private AgentStepDispatchDto CreateDispatch() =>
        new()
        {
            TargetAgentId = _target.Id,
            AutomationId = Guid.NewGuid(),
            AutomationName = "Nightly",
            RunId = Guid.NewGuid(),
            Step = new AutomationStepDto
            {
                Order = 1,
                Name = "Work",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct
            }
        };

    private sealed class SingleAgentHubClients(ISingleClientProxy agent) : IHubClients
    {
        public IClientProxy All => throw new NotSupportedException();

        public ISingleClientProxy Client(string connectionId) =>
            connectionId == ConnectionId ? agent : throw new InvalidOperationException($"Unexpected connection '{connectionId}'.");

        IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => Client(connectionId);

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

        public IClientProxy Group(string groupName) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }
}