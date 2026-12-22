using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using OmniAgent.Services;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Clients;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Linq;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentHubTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly IAbpLazyServiceProvider _lazyServiceProvider = Substitute.For<IAbpLazyServiceProvider>();
    private readonly IHubCallerClients _clients = Substitute.For<IHubCallerClients>();
    private readonly HubCallerContext _context = Substitute.For<HubCallerContext>();
    private readonly IAsyncQueryableExecuter _asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
    private readonly IAgentDelegationTargetResolver _delegationTargetResolver = Substitute.For<IAgentDelegationTargetResolver>();
    private readonly AgentHub _hub;

    public AgentHubTests()
    {
        var agentRepository = Substitute.For<IRepository<Agent, Guid>>();
        agentRepository.GetQueryableAsync().Returns(new List<Agent>().AsQueryable());

        _context.ConnectionId.Returns(ConnectionId);
        _context.Features.Returns(new FeatureCollection());
        _lazyServiceProvider.LazyGetRequiredService<AgentClientTokenResolver>().Returns(
            new AgentClientTokenResolver(agentRepository, _asyncExecuter, Substitute.For<IUnitOfWorkManager>())
        );
        _lazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>().Returns(_delegationTargetResolver);
        _lazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>()
            .Returns(new TestStringLocalizer<OmniAgentResource>());

        _hub = new AgentHub(null!, _connectionManager, new AgentActivityRegistry(), null!)
        {
            Context = _context,
            Clients = _clients,
            LazyServiceProvider = _lazyServiceProvider
        };
    }

    [Fact]
    public void Hub_should_require_the_agent_app_permission_on_every_entry_point_except_disconnect()
    {
        typeof(AgentHub).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull().Policy.ShouldBe(OmniAgentPermissions.AgentApp.Default);

        var anonymous = typeof(AgentHub)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(x => x.GetCustomAttribute<AllowAnonymousAttribute>() != null)
            .Select(x => x.Name);

        anonymous.ShouldBe([nameof(AgentHub.OnDisconnectedAsync)]);
    }

    [Fact]
    public async Task Connection_without_a_token_should_be_aborted()
    {
        await _hub.OnConnectedAsync();

        _context.Received(1).Abort();
        _connectionManager.GetUserAndAgentId(ConnectionId).ShouldBeNull();
    }

    [Fact]
    public async Task Connection_with_an_unknown_token_should_be_aborted()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[AgentClientConsts.HeaderName] = "unknown-token";
        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new TestHttpContextFeature { HttpContext = httpContext });
        _context.Features.Returns(features);

        await _hub.OnConnectedAsync();

        _context.Received(1).Abort();
        _connectionManager.GetUserAndAgentId(ConnectionId).ShouldBeNull();
    }

    [Fact]
    public async Task Disconnect_from_a_caller_that_is_not_an_agent_should_leave_the_connection_registered()
    {
        var agentId = Guid.NewGuid();
        _connectionManager.AddConnection(ConnectionId, agentId, Guid.NewGuid());
        _lazyServiceProvider.LazyGetRequiredService<ICurrentClient>().Returns(Substitute.For<ICurrentClient>());

        await _hub.OnDisconnectedAsync(null);

        _connectionManager.GetConnectionId(agentId).ShouldBe(ConnectionId);
    }

    [Fact]
    public async Task Chat_output_should_be_refused_for_an_unregistered_connection()
    {
        var agentId = Guid.NewGuid().ToString();

        (await _hub.SendChatResponse(agentId, "hi", "session")).ShouldBeFalse();
        (await _hub.SendChatStreamChunk(agentId, "hi", "session")).ShouldBeFalse();
        (await _hub.SendChatStreamEnd(agentId, "session")).ShouldBeFalse();
    }

    [Fact]
    public async Task Chat_output_should_be_refused_when_claiming_to_be_another_agent()
    {
        _connectionManager.AddConnection(ConnectionId, Guid.NewGuid(), Guid.NewGuid());
        var otherAgentId = Guid.NewGuid().ToString();

        (await _hub.SendChatResponse(otherAgentId, "hi", "session")).ShouldBeFalse();
        (await _hub.SendChatStreamChunk(otherAgentId, "hi", "session")).ShouldBeFalse();
        (await _hub.SendChatStreamEnd(otherAgentId, "session")).ShouldBeFalse();
        await _hub.SendImageResponse(otherAgentId, "data", "session");
        await _hub.SendTypingIndicator(otherAgentId, "session");
        await _hub.SendImageGenerationStatus(otherAgentId, "status", "session");
        await _hub.SendToolActivity(otherAgentId, "session", "{}");
    }

    [Fact]
    public async Task Chat_output_should_be_refused_for_a_malformed_agent_id()
    {
        _connectionManager.AddConnection(ConnectionId, Guid.NewGuid(), Guid.NewGuid());

        (await _hub.SendChatResponse("not-a-guid", "hi", "session")).ShouldBeFalse();
        await _hub.SendTypingIndicator("not-a-guid", "session");
    }

    [Fact]
    public async Task Chat_query_should_be_refused_for_an_unregistered_connection()
    {
        var response = await _hub.ExecuteChatQuery("ListAgents", null, null);

        ReadError(response).ShouldBe("Not authorized for this request.");
    }

    [Fact]
    public async Task Chat_action_proposal_should_be_refused_for_an_unregistered_connection()
    {
        var response = await _hub.ProposeChatAction(Guid.NewGuid().ToString(), "CreateAgent", "Create", "{}");

        ReadError(response).ShouldBe("Not authorized for this request.");
    }

    [Fact]
    public async Task Task_delegation_should_be_refused_for_an_unregistered_connection()
    {
        var response = await _hub.DelegateAgentTask(null, "agent", "do it", null, false, 30, null, null, null);

        ReadError(response).ShouldBe("Not authorized for this request.");
    }

    [Fact]
    public async Task Task_delegation_with_an_unknown_event_should_fall_back_to_agent_task_received()
    {
        var userId = Guid.NewGuid();
        var callerAgentId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        _connectionManager.AddConnection("target-connection", target.Id, userId);
        _lazyServiceProvider.LazyGetRequiredService<AgentPluginManager>().Returns(
            new AgentPluginManager(
                Options.Create(new AgentPluginOptions()),
                new ServiceCollection().BuildServiceProvider(),
                Substitute.For<IStringEncryptionService>()
            )
        );

        var management = Substitute.For<IChatAgentManagementAppService>();
        management.ResolveAgentIdAsync(userId, target.Name).Returns(target.Id);
        _lazyServiceProvider.LazyGetRequiredService<IChatAgentManagementAppService>().Returns(management);

        var taskService = Substitute.For<IAgentTaskAppService>();
        taskService.CreateAsync(Arg.Any<CreateAgentTaskDto>()).Returns(
            new AgentTaskDto
            {
                Id = Guid.NewGuid(),
                OwnerUserId = userId,
                FromAgentId = callerAgentId,
                ToAgentId = target.Id,
                ToAgentName = target.Name,
                EventName = "AgentTaskReceived",
                TaskText = "do it"
            }
        );
        _lazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>().Returns(taskService);

        await CreateHub((userId, callerAgentId)).DelegateAgentTask(null, target.Name, "do it", null, false, 30, null, null, "UnknownEvent");

        await taskService.Received(1).CreateAsync(Arg.Is<CreateAgentTaskDto>(x => x.EventName == "AgentTaskReceived"));
        await _delegationTargetResolver.Received(1).GetEventRunInputsAsync(target.Id, "AgentTaskReceived");
    }

    [Fact]
    public async Task Pending_message_should_be_redelivered_as_agent_message_received_when_the_agent_connects()
    {
        var userId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[AgentClientConsts.HeaderName] = "agent-token";
        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new TestHttpContextFeature { HttpContext = httpContext });
        _context.Features.Returns(features);
        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AgentClientIdentity>>())
            .Returns(new AgentClientIdentity(agentId, userId));
        _lazyServiceProvider.LazyGetRequiredService<IRepository<Agent, Guid>>()
            .FindAsync(agentId)
            .Returns(new Agent(agentId) { Name = "Target", UserId = userId });
        var taskService = Substitute.For<IAgentTaskAppService>();
        taskService.GetUndeliveredForAgentAsync(userId, agentId).Returns(
            [
                new AgentTaskDto
                {
                    Id = Guid.NewGuid(),
                    OwnerUserId = userId,
                    FromAgentId = Guid.NewGuid(),
                    ToAgentId = agentId,
                    ToAgentName = "Target",
                    EventName = "AgentMessageReceived",
                    TaskText = "hello",
                    Status = AgentTaskStatus.Pending
                }
            ]
        );
        _lazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>().Returns(taskService);
        _delegationTargetResolver.GetEventRunInputsAsync(agentId, "AgentMessageReceived").Returns([]);
        var eventBus = Substitute.For<IDistributedEventBus>();
        var hub = new AgentHub(
            new AgentChatService(
                Substitute.For<IHubContext<AgentHub>>(),
                _connectionManager,
                eventBus,
                new AgentChatStreamBatcher(eventBus),
                new AgentActivityRegistry(),
                new AutomationDispatchSignal(),
                Substitute.For<IServiceScopeFactory>(),
                Substitute.For<ILogger<AgentChatService>>()
            ),
            _connectionManager,
            new AgentActivityRegistry(),
            null!
        )
        {
            Context = _context,
            Clients = _clients,
            Groups = Substitute.For<IGroupManager>(),
            LazyServiceProvider = _lazyServiceProvider
        };

        await hub.OnConnectedAsync();

        await _delegationTargetResolver.Received(1).GetEventRunInputsAsync(agentId, "AgentMessageReceived");
        await _delegationTargetResolver.DidNotReceive().GetEventRunInputsAsync(agentId, "AgentTaskReceived");
    }

    [Fact]
    public async Task Published_events_should_be_dropped_for_an_unregistered_connection()
    {
        await _hub.PublishAgentEvent("Custom", new Dictionary<string, string?>());

        (await _hub.PublishAgentEventWithResponse("Custom", new Dictionary<string, string?>())).ShouldBeEmpty();
        _clients.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Published_events_should_be_dropped_when_the_agent_has_no_owner()
    {
        _connectionManager.AddConnection(ConnectionId, Guid.NewGuid());

        await _hub.PublishAgentEvent("Custom", new Dictionary<string, string?>());

        (await _hub.PublishAgentEventWithResponse("Custom", new Dictionary<string, string?>())).ShouldBeEmpty();
        _clients.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Automation_delegation_should_be_refused_for_an_unregistered_connection()
    {
        var response = await _hub.PrepareAutomationDelegation(Guid.NewGuid(), 1);

        ReadError(response).ShouldBe("Not authorized for this request.");
    }

    [Fact]
    public async Task Automation_delegation_should_stop_at_the_max_depth()
    {
        var hub = CreateHub((Guid.NewGuid(), Guid.NewGuid()));

        var response = await hub.PrepareAutomationDelegation(Guid.NewGuid(), AgentDelegationLimits.MaxDepth + 1);

        ReadError(response).ShouldNotBeNull().ShouldContain("AgentTaskMaxDepthExceeded");
    }

    [Fact]
    public async Task Automation_delegation_should_refuse_the_caller_agent_itself()
    {
        var callerAgentId = Guid.NewGuid();
        var hub = CreateHub((Guid.NewGuid(), callerAgentId));

        var response = await hub.PrepareAutomationDelegation(callerAgentId, 1);

        ReadError(response).ShouldBe("AgentTaskSelfDelegationNotAllowed");
    }

    [Fact]
    public async Task Automation_delegation_should_fail_fast_when_the_target_agent_is_offline()
    {
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = Guid.NewGuid() };
        _delegationTargetResolver.ResolveTargetAsync(Arg.Any<Guid>(), target.Id).Returns(target);
        _delegationTargetResolver.GetTaskReceivedRunInputsAsync(target.Id).Returns([new AutomationRunStartInput { Automation = CreateTaskAutomation(target.Id) }]);
        var hub = CreateHub((Guid.NewGuid(), Guid.NewGuid()));

        var response = await hub.PrepareAutomationDelegation(target.Id, 1);

        ReadError(response).ShouldNotBeNull().ShouldContain("DelegateTargetOffline");
    }

    [Fact]
    public async Task Automation_delegation_should_allocate_a_run_id_per_target_automation()
    {
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = Guid.NewGuid() };
        var automation = CreateTaskAutomation(target.Id);
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(Arg.Any<Guid>(), target.Id).Returns(target);
        _delegationTargetResolver.GetTaskReceivedRunInputsAsync(target.Id).Returns([new AutomationRunStartInput { Automation = automation }]);
        var hub = CreateHub((Guid.NewGuid(), Guid.NewGuid()));

        var response = await hub.PrepareAutomationDelegation(target.Id, 1);

        using var document = JsonDocument.Parse(response);
        var run = document.RootElement.GetProperty("Runs").EnumerateArray().ShouldHaveSingleItem();
        run.GetProperty("AutomationId").GetGuid().ShouldBe(automation.Id);
        run.GetProperty("RunId").GetGuid().ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Event_trigger_should_match_server_automations_for_the_caller_agent()
    {
        var userId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        _connectionManager.AddConnection(ConnectionId, agentId, userId);
        var dispatcher = Substitute.For<IAutomationEventDispatcher>();
        dispatcher.StartAsync(agentId, userId, "FileChanged", Arg.Any<Dictionary<string, string?>>(), false, null)
            .Returns(Task.FromResult(new List<AutomationRun>()));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationEventDispatcher>().Returns(dispatcher);

        await _hub.SendEventTriggeredAutomations("FileChanged", new Dictionary<string, string?> { ["Path"] = "x" });

        await dispatcher.Received(1).StartAsync(
            agentId,
            userId,
            "FileChanged",
            Arg.Is<Dictionary<string, string?>>(x => x["Path"] == "x"),
            false,
            null
        );
    }

    [Fact]
    public async Task Event_trigger_with_response_should_return_the_finished_run_result()
    {
        var userId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        _connectionManager.AddConnection(ConnectionId, agentId, userId);

        var run = new AutomationRun(Guid.NewGuid())
        {
            AutomationId = Guid.NewGuid(),
            OwnerUserId = userId,
            AutomationName = "Watcher",
            Status = AutomationRunStatus.Completed,
            StartTime = DateTime.UtcNow,
            EndTime = DateTime.UtcNow,
            DeadlineUtc = DateTime.UtcNow.AddMinutes(10)
        };
        run.Steps.Add(
            new AutomationStepRun(Guid.NewGuid())
            {
                AutomationRunId = run.Id,
                Order = 1,
                Name = "Read",
                Status = AutomationStepStatus.Completed,
                Result = "the file content",
                Step = new AutomationStep { Order = 1, Name = "Read" }
            }
        );

        var dispatcher = Substitute.For<IAutomationEventDispatcher>();
        dispatcher.StartAsync(agentId, userId, "FileChanged", Arg.Any<Dictionary<string, string?>>(), false, null)
            .Returns(Task.FromResult(new List<AutomationRun> { run }));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationEventDispatcher>().Returns(dispatcher);

        var waiter = Substitute.For<IAutomationRunWaiter>();
        waiter.WaitAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<Func<CancellationToken, Task>?>()
            )
            .Returns(Task.FromResult(new List<AutomationRun> { run }));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunWaiter>().Returns(waiter);

        var responses = await _hub.SendEventTriggeredAutomationsWithResponse("FileChanged", []);

        var response = responses.ShouldHaveSingleItem();
        response["success"].ShouldBe(true);
        response["result"].ShouldBe("the file content");
    }

    [Fact]
    public async Task Step_dispatch_should_send_the_step_to_the_target_agent_and_return_its_result()
    {
        var userId = Guid.NewGuid();
        var callerAgentId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        var dispatch = CreateDispatch(target.Id);
        var expected = new AgentStepDispatchResultDto
        {
            RunId = dispatch.RunId,
            Success = true,
            Result = "done",
            Status = AgentRunStatus.Completed
        };
        var proxy = CreateTargetProxy(_ => Task.FromResult(expected));

        var hub = CreateHub((userId, callerAgentId));
        hub.Clients = new TestHubCallerClients(proxy);

        var result = await hub.ExecuteStep(dispatch, CancellationToken.None);

        result.ShouldBeSameAs(expected);
        await proxy.Received(1).InvokeCoreAsync<AgentStepDispatchResultDto>(
            "ExecuteStep",
            Arg.Is<object?[]>(args => args != null && args[0] == dispatch),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Step_dispatch_should_be_refused_for_an_unregistered_connection()
    {
        var dispatch = CreateDispatch(Guid.NewGuid());

        var result = await _hub.ExecuteStep(dispatch, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("AgentClientNotAuthorized");
        await _delegationTargetResolver.DidNotReceive().ResolveTargetAsync(Arg.Any<Guid>(), Arg.Any<Guid>());
    }

    [Fact]
    public async Task Step_dispatch_should_return_the_authorization_error_when_the_target_is_not_shared()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = Guid.NewGuid() };
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id)
            .Returns(Task.FromException<Agent>(new UserFriendlyException("DelegateTargetNotShared")));
        var dispatch = CreateDispatch(target.Id);

        var result = await CreateHub((userId, Guid.NewGuid())).ExecuteStep(dispatch, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("DelegateTargetNotShared");
    }

    [Fact]
    public async Task Step_dispatch_should_fail_when_the_target_agent_is_offline()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        var dispatch = CreateDispatch(target.Id);

        var result = await CreateHub((userId, Guid.NewGuid())).ExecuteStep(dispatch, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("ExecuteStepTargetOffline");
        _clients.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Step_dispatch_should_time_out_and_cancel_the_target_run()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        var dispatch = CreateDispatch(target.Id);
        dispatch.TimeoutSeconds = 1;
        var proxy = CreateTargetProxy(
            token =>
            {
                return WaitForCancellationAsync(token);
            }
        );

        var hub = CreateHub((userId, Guid.NewGuid()));
        hub.Clients = new TestHubCallerClients(proxy);

        var result = await hub.ExecuteStep(dispatch, CancellationToken.None);

        result.Status.ShouldBe(AgentRunStatus.TimedOut);
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("ExecuteStepTimedOut");
        await proxy.Received(1).SendCoreAsync("CancelAgentRuns", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Step_dispatch_should_cancel_the_target_run_when_the_invocation_fails()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        var dispatch = CreateDispatch(target.Id);
        var proxy = CreateTargetProxy(_ => Task.FromException<AgentStepDispatchResultDto>(new IOException("connection lost")));

        var hub = CreateHub((userId, Guid.NewGuid()));
        hub.Clients = new TestHubCallerClients(proxy);

        var result = await hub.ExecuteStep(dispatch, CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldNotBeNull().ShouldContain("connection lost");
        await proxy.Received(1).SendCoreAsync("CancelAgentRuns", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_valid_agent_token_should_register_the_connection_and_publish_presence()
    {
        var agentId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[AgentClientConsts.HeaderName] = "agent-token";
        httpContext.Request.Headers[AgentClientConsts.MultipleAttachmentsHeaderName] = "True";
        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new TestHttpContextFeature { HttpContext = httpContext });
        _context.Features.Returns(features);
        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AgentClientIdentity>>())
            .Returns(new AgentClientIdentity(agentId, userId));
        var eventBus = Substitute.For<IDistributedEventBus>();
        var presenceStore = Substitute.For<IAgentPresenceStore>();
        _lazyServiceProvider.LazyGetRequiredService<IAgentPresenceStore>().Returns(presenceStore);
        var hub = new AgentHub(
            new AgentChatService(
                Substitute.For<IHubContext<AgentHub>>(),
                _connectionManager,
                eventBus,
                new AgentChatStreamBatcher(eventBus),
                new AgentActivityRegistry(),
                new AutomationDispatchSignal(),
                Substitute.For<IServiceScopeFactory>(),
                Substitute.For<ILogger<AgentChatService>>()
            ),
            _connectionManager,
            new AgentActivityRegistry(),
            null!
        )
        {
            Context = _context,
            Clients = _clients,
            Groups = Substitute.For<IGroupManager>(),
            LazyServiceProvider = _lazyServiceProvider
        };

        await hub.OnConnectedAsync();

        _connectionManager.GetConnectionId(agentId).ShouldBe(ConnectionId);
        _connectionManager.SupportsMultipleAttachments(agentId).ShouldBeTrue();
        await presenceStore.Received(1).SetOnlineAsync(agentId, ConnectionId);
        await eventBus.Received(1).PublishAsync(
            Arg.Is<AgentPresenceEto>(x => x.AgentId == agentId && x.UserId == userId && x.IsConnected),
            Arg.Any<bool>(),
            Arg.Any<bool>()
        );
    }

    [Fact]
    public async Task Delegated_automation_step_should_start_a_server_run_and_return_its_result()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        var automation = CreateTaskAutomation(target.Id);
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        _delegationTargetResolver.GetTaskReceivedRunInputsAsync(target.Id).Returns([new AutomationRunStartInput { Automation = automation }]);

        var runId = Guid.NewGuid();
        AutomationRunStartInput? started = null;
        var starter = Substitute.For<IAutomationRunStarter>();
        starter.StartAsync(Arg.Any<AutomationRunStartInput>()).Returns(
            call =>
            {
                started = call.Arg<AutomationRunStartInput>();

                return Task.FromResult<AutomationRun?>(CreateServerRun(runId, automation, started));
            }
        );
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunStarter>().Returns(starter);

        var waiter = Substitute.For<IAutomationRunWaiter>();
        waiter.WaitAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<Func<CancellationToken, Task>?>()
            )
            .Returns(Task.FromResult(new List<AutomationRun> { CreateCompletedServerRun(runId, automation) }));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunWaiter>().Returns(waiter);

        var runsJson = JsonSerializer.Serialize(
            new List<AutomationDelegationRun>
            {
                new() { AutomationId = automation.Id, AutomationName = automation.Name, RunId = runId }
            }
        );

        var response = await CreateHub((userId, Guid.NewGuid()))
            .DelegateAutomationStepTask(target.Id, "do it", runsJson, 1, 30, Guid.NewGuid());

        using var document = JsonDocument.Parse(response);
        document.RootElement.GetProperty("Success").GetBoolean().ShouldBeTrue();
        document.RootElement.GetProperty("Result").GetString().ShouldBe("the target output");
        started.ShouldNotBeNull().RunId.ShouldBe(runId);
        started.TriggerEventName.ShouldBe("AgentTaskReceived");
        started.TriggerEventData["TaskText"].ShouldBe("do it");
        started.ParentRunId.ShouldNotBeNull();
    }

    [Fact]
    public async Task Delegated_automation_step_should_report_a_timeout_and_cancel_the_run()
    {
        var userId = Guid.NewGuid();
        var target = new Agent(Guid.NewGuid()) { Name = "Target", UserId = userId };
        var automation = CreateTaskAutomation(target.Id);
        _connectionManager.AddConnection("target-connection", target.Id, target.UserId);
        _delegationTargetResolver.ResolveTargetAsync(userId, target.Id).Returns(target);
        _delegationTargetResolver.GetTaskReceivedRunInputsAsync(target.Id).Returns([new AutomationRunStartInput { Automation = automation }]);

        var runId = Guid.NewGuid();
        var starter = Substitute.For<IAutomationRunStarter>();
        starter.StartAsync(Arg.Any<AutomationRunStartInput>())
            .Returns(call => Task.FromResult<AutomationRun?>(CreateServerRun(runId, automation, call.Arg<AutomationRunStartInput>())));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunStarter>().Returns(starter);

        var waiter = Substitute.For<IAutomationRunWaiter>();
        waiter.WaitAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<Func<CancellationToken, Task>?>()
            )
            .Returns(Task.FromResult(new List<AutomationRun> { CreateServerRun(runId, automation, new AutomationRunStartInput { Automation = automation }) }));
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunWaiter>().Returns(waiter);

        var canceller = Substitute.For<IAutomationRunCanceller>();
        _lazyServiceProvider.LazyGetRequiredService<IAutomationRunCanceller>().Returns(canceller);

        var runsJson = JsonSerializer.Serialize(
            new List<AutomationDelegationRun>
            {
                new() { AutomationId = automation.Id, AutomationName = automation.Name, RunId = runId }
            }
        );

        var response = await CreateHub((userId, Guid.NewGuid()))
            .DelegateAutomationStepTask(target.Id, "do it", runsJson, 1, 30, null);

        using var document = JsonDocument.Parse(response);
        document.RootElement.GetProperty("TimedOut").GetBoolean().ShouldBeTrue();
        await canceller.Received(1).CancelRunAsync(runId, Arg.Any<CancellationToken>());
    }

    private static AutomationRun CreateServerRun(Guid runId, Automation automation, AutomationRunStartInput input)
    {
        var run = new AutomationRun(runId)
        {
            AutomationId = automation.Id,
            OwnerUserId = automation.UserId,
            AutomationName = automation.Name,
            TriggerType = AutomationType.EventTriggered,
            TriggerEventName = input.TriggerEventName,
            TriggerEventData = input.TriggerEventData,
            ParentRunId = input.ParentRunId,
            Status = AutomationRunStatus.Running,
            StartTime = DateTime.UtcNow,
            DeadlineUtc = DateTime.UtcNow.AddMinutes(30)
        };

        return run;
    }

    private static AutomationRun CreateCompletedServerRun(Guid runId, Automation automation)
    {
        var run = CreateServerRun(runId, automation, new AutomationRunStartInput { Automation = automation });
        run.Status = AutomationRunStatus.Completed;
        run.EndTime = DateTime.UtcNow;
        run.Duration = TimeSpan.FromSeconds(1);
        run.Steps.Add(
            new AutomationStepRun(Guid.NewGuid())
            {
                AutomationRunId = run.Id,
                Order = 1,
                Name = "Task",
                TargetAgentId = automation.Steps[0].TargetAgentId,
                AgentRunId = Guid.NewGuid(),
                Status = AutomationStepStatus.Completed,
                Result = "the target output",
                Step = automation.Steps[0]
            }
        );

        return run;
    }

    private static ISingleClientProxy CreateTargetProxy(
        Func<CancellationToken, Task<AgentStepDispatchResultDto>> handler)
    {
        var proxy = Substitute.For<ISingleClientProxy>();
        proxy.InvokeCoreAsync<AgentStepDispatchResultDto>(
                Arg.Any<string>(),
                Arg.Any<object?[]>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo => handler(callInfo.ArgAt<CancellationToken>(2)));

        return proxy;
    }

    private static async Task<AgentStepDispatchResultDto> WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);

        return new AgentStepDispatchResultDto();
    }

    private static AgentStepDispatchDto CreateDispatch(Guid targetAgentId) =>
        new()
        {
            TargetAgentId = targetAgentId,
            AutomationId = Guid.NewGuid(),
            AutomationName = "Nightly",
            RunId = Guid.NewGuid(),
            ParentRunId = Guid.NewGuid(),
            Step = new AutomationStepDto
            {
                Order = 1,
                Name = "Work",
                Action = "Local-Echo",
                ExecutionType = AutomationStepExecutionType.Direct
            }
        };

    private AgentHub CreateHub((Guid UserId, Guid AgentId)? caller) =>
        new TestAgentHub(caller, _connectionManager)
        {
            Context = _context,
            Clients = _clients,
            LazyServiceProvider = _lazyServiceProvider
        };

    private static Automation CreateTaskAutomation(Guid agentId) =>
        new(Guid.NewGuid())
        {
            Name = "Agent task",
            Description = "Runs tasks from other agents.",
            Type = AutomationType.EventTriggered,
            TriggerEventName = "AgentTaskReceived",
            IsActive = true,
            Steps = [new AutomationStep { Order = 1, Name = "Task", TargetAgentId = agentId }]
        };

    private static string? ReadError(string json) => JsonDocument.Parse(json).RootElement.GetProperty("error").GetString();

    private sealed class TestAgentHub(
        (Guid UserId, Guid AgentId)? caller,
        AgentConnectionManager connectionManager)
        : AgentHub(null!, connectionManager, new AgentActivityRegistry(), null!)
    {
        protected override Task<(Guid UserId, Guid AgentId)?> ResolveCallerAsync(string? sessionId) =>
            Task.FromResult(caller);
    }

    // The SignalR interfaces mix generic and non-generic members with the same name, which NSubstitute cannot proxy.
    private sealed class TestHubCallerClients(ISingleClientProxy client) : IHubCallerClients
    {
        public ISingleClientProxy Client(string connectionId) => client;

        public ISingleClientProxy Caller => throw new NotSupportedException();

        public IClientProxy All => throw new NotSupportedException();

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => client;

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

        public IClientProxy Group(string groupName) => throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

        public IClientProxy Others => throw new NotSupportedException();

        public IClientProxy OthersInGroup(string groupName) => throw new NotSupportedException();

        IClientProxy IHubCallerClients<IClientProxy>.Caller => throw new NotSupportedException();
    }

    private sealed class TestHttpContextFeature : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; }
    }
}