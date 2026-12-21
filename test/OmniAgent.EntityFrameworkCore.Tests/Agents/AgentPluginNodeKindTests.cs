using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Agents.Plugins;
using OmniAgent.BackgroundJobs;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentPluginNodeKindTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IAgentAppService AgentService => ServiceProvider.GetRequiredService<IAgentAppService>();

    private IRepository<Agent, Guid> AgentRepository => ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();

    private IRepository<Node, Guid> NodeRepository => ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IHangfireJobManager>(new FakeJobManager()));
    }

    [Fact]
    public async Task Enabling_A_Plugin_Unsupported_By_The_Node_Kind_Should_Be_Rejected()
    {
        var (owner, agent) = await CreateAgentAsync(NodeKind.Docker);

        using (UseUser(owner.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            await Should.ThrowAsync<UserFriendlyException>(
                () => WithUnitOfWorkAsync(
                    () => AgentService.UpsertAsync(CreateUpsert(dto, agent.NodeId, CreateFileSystemPlugin()))
                )
            );
        }
    }

    [Fact]
    public async Task Moving_To_A_Node_Kind_That_Does_Not_Support_A_Plugin_Should_Disable_It()
    {
        var (owner, agent) = await CreateAgentAsync(NodeKind.LocalWorker, enableFileSystem: true);
        var dockerNode = await CreateNodeAsync(NodeKind.Docker);

        using (UseUser(owner.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));
            var plugin = dto.Plugins.Single(x => x.PluginName == "FileSystem");

            var result = await WithUnitOfWorkAsync(
                () => AgentService.UpsertAsync(
                    CreateUpsert(dto, dockerNode.Id, CreateFileSystemPlugin(plugin.Id))
                )
            );

            result.NodeKind.ShouldBe(NodeKind.Docker);
            result.DisabledPlugins.ShouldContain("FileSystem");
            result.Plugins.Single(x => x.PluginName == "FileSystem").IsEnabled.ShouldBeFalse();
        }

        var moved = await WithUnitOfWorkAsync(
            async () => await (await AgentRepository.WithDetailsAsync(x => x.Plugins)).SingleAsync(x => x.Id == agent.Id)
        );

        moved.Plugins.Single(x => x.PluginName == "FileSystem").IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public async Task Enabling_A_Stdio_Mcp_Server_On_A_Docker_Node_Should_Be_Rejected()
    {
        var (owner, agent) = await CreateAgentAsync(NodeKind.Docker);
        await GrantPermissionAsync(OmniAgentPermissions.AgentHostAccess, owner.Id);

        using (UseUser(owner.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            await Should.ThrowAsync<UserFriendlyException>(
                () => WithUnitOfWorkAsync(
                    () => AgentService.UpsertAsync(
                        CreateUpsert(dto, agent.NodeId, mcpServer: CreateStdioMcpServer())
                    )
                )
            );
        }
    }

    [Fact]
    public async Task Inactive_Stdio_Mcp_Server_On_A_Docker_Node_Should_Be_Allowed()
    {
        var (owner, agent) = await CreateAgentAsync(NodeKind.Docker);
        await GrantPermissionAsync(OmniAgentPermissions.AgentHostAccess, owner.Id);

        using (UseUser(owner.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            var result = await WithUnitOfWorkAsync(
                () => AgentService.UpsertAsync(
                    CreateUpsert(dto, agent.NodeId, mcpServer: CreateStdioMcpServer(isActive: false))
                )
            );

            result.McpServers.ShouldHaveSingleItem().IsActive.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Enabling_A_Stdio_Mcp_Server_On_A_Local_Worker_Node_Should_Be_Allowed()
    {
        var (owner, agent) = await CreateAgentAsync(NodeKind.LocalWorker);
        await GrantPermissionAsync(OmniAgentPermissions.AgentHostAccess, owner.Id);

        using (UseUser(owner.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            var result = await WithUnitOfWorkAsync(
                () => AgentService.UpsertAsync(CreateUpsert(dto, agent.NodeId, mcpServer: CreateStdioMcpServer()))
            );

            result.McpServers.ShouldHaveSingleItem().TransportType.ShouldBe(AgentMcpTransportType.Stdio);
        }
    }

    private static AgentUpsertDto CreateUpsert(
        AgentDto agent,
        Guid nodeId,
        AgentPluginUpsertDto? plugin = null,
        AgentMcpServerUpsertDto? mcpServer = null) => new()
    {
        Id = agent.Id,
        ConcurrencyStamp = agent.ConcurrencyStamp,
        NodeId = nodeId,
        UserId = agent.UserId,
        Status = agent.Status,
        Name = agent.Name,
        Version = agent.Version,
        ModelConfig = new AgentModelConfigUpsertDto
        {
            Id = agent.ModelConfig.Id,
            ConcurrencyStamp = agent.ModelConfig.ConcurrencyStamp,
            Type = agent.ModelConfig.Type,
            Model = agent.ModelConfig.Model
        },
        Plugins = plugin == null ? [] : [plugin],
        McpServers = mcpServer == null ? [] : [mcpServer]
    };

    private static AgentMcpServerUpsertDto CreateStdioMcpServer(bool isActive = true) => new()
    {
        Name = "stdio",
        Endpoint = "npx some-server",
        TransportType = AgentMcpTransportType.Stdio,
        IsActive = isActive
    };

    private static AgentPluginUpsertDto CreateFileSystemPlugin(Guid? id = null) => new()
    {
        Id = id,
        PluginName = "FileSystem",
        IsEnabled = true,
        Configuration = new AgentPluginConfigurationDictionary
        {
            ["AllowedRoots"] = new List<string> { Path.GetTempPath() }
        }
    };

    private async Task<(IdentityUser Owner, Agent Agent)> CreateAgentAsync(NodeKind nodeKind, bool enableFileSystem = false)
    {
        var ownerId = Guid.NewGuid();
        var owner = await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(ownerId, $"user-{ownerId:N}", $"{ownerId:N}@test.local"), autoSave: true);
        var node = await CreateNodeAsync(nodeKind);

        var agent = new Agent(Guid.NewGuid())
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Running,
            UserId = owner.Id,
            NodeId = node.Id,
            ContainerId = "container",
            ModelConfig = new AgentModelConfig
            {
                Type = AgentModelProviderIds.OpenAI,
                Model = "gpt-test",
                MaxInputTokens = 128000,
                MaxOutputTokens = 8192,
                Temperature = 1,
                TopP = 1
            }
        };

        if (enableFileSystem)
        {
            agent.Plugins.Add(
                new AgentPlugin(Guid.NewGuid())
                {
                    AgentId = agent.Id,
                    PluginName = "FileSystem",
                    IsEnabled = true,
                    Configuration = new AgentPluginConfigurationDictionary
                    {
                        ["AllowedRoots"] = new List<string> { Path.GetTempPath() }
                    }
                }
            );
        }

        await AgentRepository.InsertAsync(agent, autoSave: true);

        return (owner, agent);
    }

    private Task<Node> CreateNodeAsync(NodeKind nodeKind) =>
        NodeRepository.InsertAsync(
            new Node(Guid.NewGuid())
            {
                Name = $"node-{Guid.NewGuid():N}",
                Kind = nodeKind,
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            },
            autoSave: true
        );

    private Task GrantPermissionAsync(string permission, Guid userId) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                permission,
                UserPermissionValueProvider.ProviderName,
                userId.ToString(),
                true
            )
        );

    private IDisposable UseUser(Guid userId) =>
        ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity([new Claim(AbpClaimTypes.UserId, userId.ToString())], "Test")));
}