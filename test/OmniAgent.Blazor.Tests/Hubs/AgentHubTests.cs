using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Services;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp.Clients;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.Blazor.Hubs;

public class AgentHubTests
{
    private const string ConnectionId = "connection-1";

    private readonly AgentConnectionManager _connectionManager = new();
    private readonly IAbpLazyServiceProvider _lazyServiceProvider = Substitute.For<IAbpLazyServiceProvider>();
    private readonly IHubCallerClients _clients = Substitute.For<IHubCallerClients>();
    private readonly HubCallerContext _context = Substitute.For<HubCallerContext>();
    private readonly IAsyncQueryableExecuter _asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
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
        var response = await _hub.DelegateAgentTask(null, "agent", "do it", null, false, 30, null, null, 0, null);

        ReadError(response).ShouldBe("Not authorized for this request.");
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
    public async Task Task_updates_should_ignore_malformed_task_ids()
    {
        _connectionManager.AddConnection(ConnectionId, Guid.NewGuid(), Guid.NewGuid());

        await Should.NotThrowAsync(() => _hub.MarkAgentTaskRunning("not-a-guid"));
        await Should.NotThrowAsync(() => _hub.CompleteAgentTask("not-a-guid", true, "done", null));
    }

    private static string? ReadError(string json) => JsonDocument.Parse(json).RootElement.GetProperty("error").GetString();

    private sealed class TestHttpContextFeature : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; }
    }
}