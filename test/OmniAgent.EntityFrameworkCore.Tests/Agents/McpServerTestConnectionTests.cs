using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class McpServerTestConnectionTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string Command = "npx -y some-server";

    private readonly FakeStdioTester _stdioTester = new();

    private IAgentMcpAppService McpService => ServiceProvider.GetRequiredService<IAgentMcpAppService>();

    private IRepository<AgentMcpServer, Guid> McpServers => ServiceProvider.GetRequiredService<IRepository<AgentMcpServer, Guid>>();

    // The test base allows everything; these tests need the real permission checks.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        // The fake is read lazily because this runs before the field initializers of this class.
        services.AddTransient<IAgentMcpStdioTester>(_ => _stdioTester);
    }

    [Fact]
    public async Task Stdio_Test_Should_Require_Host_Access()
    {
        var owner = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Stdio, Command);

        using (SignIn(owner.Id))
        {
            await Should.ThrowAsync<UserFriendlyException>(() => McpService.TestConnectionAsync(Request(server)));
        }

        _stdioTester.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Stdio_Test_Should_Require_Host_Access_Of_The_Agent_Owner()
    {
        var owner = await CreateUserAsync();
        var manager = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Stdio, Command);
        await GrantAsync(manager.Id, OmniAgentPermissions.AgentHostAccess);
        await GrantAsync(manager.Id, OmniAgentPermissions.Agents.Upsert);

        using (SignIn(manager.Id))
        {
            await Should.ThrowAsync<UserFriendlyException>(() => McpService.TestConnectionAsync(Request(server)));
        }

        _stdioTester.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Other_Users_Should_Not_Test_Or_Read_Status()
    {
        var owner = await CreateUserAsync();
        var outsider = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Stdio, Command);
        await GrantAsync(outsider.Id, OmniAgentPermissions.AgentHostAccess);

        using (SignIn(outsider.Id))
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => McpService.TestConnectionAsync(Request(server)));
            await Should.ThrowAsync<EntityNotFoundException>(() => McpService.GetTestStatusesAsync(server.AgentId));
        }

        _stdioTester.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Stdio_Test_Should_Require_A_Saved_And_Connected_Agent()
    {
        var owner = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Stdio, Command);
        await GrantAsync(owner.Id, OmniAgentPermissions.AgentHostAccess);
        _stdioTester.Result = null;

        using (SignIn(owner.Id))
        {
            var unsaved = Request(server);
            unsaved.AgentId = null;

            await Should.ThrowAsync<UserFriendlyException>(() => McpService.TestConnectionAsync(unsaved));
            _stdioTester.Calls.ShouldBe(0);

            await Should.ThrowAsync<UserFriendlyException>(() => McpService.TestConnectionAsync(Request(server)));
            _stdioTester.Calls.ShouldBe(1);
        }
    }

    [Fact]
    public async Task Result_Should_Be_Kept_For_The_Saved_Command_Only()
    {
        var owner = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Stdio, Command);
        await GrantAsync(owner.Id, OmniAgentPermissions.AgentHostAccess);
        var stamp = (await McpServers.GetAsync(server.Id)).ConcurrencyStamp;

        using (SignIn(owner.Id))
        {
            (await McpService.TestConnectionAsync(Request(server))).Success.ShouldBeTrue();

            var other = Request(server);
            other.Server.Endpoint = "npx other-server";
            _stdioTester.Result = new McpServerTestResultDto { Error = McpServerTestError.ProcessFailed };
            await McpService.TestConnectionAsync(other);

            var status = (await McpService.GetTestStatusesAsync(server.AgentId)).ShouldHaveSingleItem();
            status.McpServerId.ShouldBe(server.Id);
            status.Success.ShouldBeTrue();
            status.ToolCount.ShouldBe(1);
        }

        // Saving the agent afterwards must not hit a concurrency conflict.
        (await McpServers.GetAsync(server.Id)).ConcurrencyStamp.ShouldBe(stamp);
    }

    [Fact]
    public async Task Http_Test_Should_Block_Private_Addresses()
    {
        var owner = await CreateUserAsync();
        var server = await CreateServerAsync(owner.Id, AgentMcpTransportType.Http, "http://127.0.0.1:9/mcp");

        using (SignIn(owner.Id))
        {
            var result = await McpService.TestConnectionAsync(Request(server));

            result.Success.ShouldBeFalse();
            result.Error.ShouldBe(McpServerTestError.Blocked);
            (await McpService.GetTestStatusesAsync(server.AgentId)).ShouldHaveSingleItem().Error.ShouldBe(McpServerTestError.Blocked);
        }
    }

    private static McpServerTestRequestDto Request(AgentMcpServer server) => new()
    {
        AgentId = server.AgentId,
        Server = new AgentMcpServerUpsertDto
        {
            Id = server.Id,
            Name = server.Name,
            Endpoint = server.Endpoint,
            TransportType = server.TransportType
        }
    };

    private Task<IdentityUser> CreateUserAsync()
    {
        var id = Guid.NewGuid();

        return ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(id, $"user-{id:N}", $"{id:N}@test.local"), autoSave: true);
    }

    private async Task<AgentMcpServer> CreateServerAsync(Guid userId, AgentMcpTransportType transportType, string endpoint)
    {
        var node = await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(
            new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 10 },
            autoSave: true
        );

        var agent = new Agent(Guid.NewGuid())
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Running,
            UserId = userId,
            NodeId = node.Id,
            ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
        };
        var server = new AgentMcpServer(Guid.NewGuid())
        {
            AgentId = agent.Id,
            Name = "mcp",
            Endpoint = endpoint,
            TransportType = transportType,
            IsActive = true
        };
        agent.McpServers.Add(server);

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return server;
    }

    // Permission grants are cached until the unit of work that changes them completes.
    private Task GrantAsync(Guid userId, string permission) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>()
                .SetAsync(permission, UserPermissionValueProvider.ProviderName, userId.ToString(), true)
        );

    private IDisposable SignIn(Guid userId) =>
        GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(new List<Claim> { new(AbpClaimTypes.UserId, userId.ToString()) }, "Test")));

    private sealed class FakeStdioTester : IAgentMcpStdioTester
    {
        public int Calls { get; private set; }

        public McpServerTestResultDto? Result { get; set; } = new()
        {
            Success = true,
            Tools = [new McpServerToolDto { Name = "echo" }]
        };

        public Task<McpServerTestResultDto?> TestAsync(Guid agentId, McpStdioTestDto input)
        {
            Calls++;

            return Task.FromResult(Result);
        }
    }
}