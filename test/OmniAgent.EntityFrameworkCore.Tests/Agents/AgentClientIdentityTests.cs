using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OmniAgent.Agents.Jobs;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentClientIdentityTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IAgentAppService AgentAppService => ServiceProvider.GetRequiredService<IAgentAppService>();

    private async Task<Guid> CreateUserAsync(Guid? roleId = null)
    {
        var userId = Guid.NewGuid();
        var user = new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local");

        if (roleId.HasValue)
        {
            user.AddRole(roleId.Value);
        }

        await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>().InsertAsync(user, autoSave: true);

        return userId;
    }

    private async Task<Agent> CreateAgentAsync(Guid userId, NodeKind nodeKind = NodeKind.Docker)
    {
        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Kind = nodeKind,
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent(Guid.NewGuid())
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Stopped,
            UserId = userId,
            NodeId = node.Id,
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

        agent.Plugins.Add(
            new AgentPlugin(Guid.NewGuid())
            {
                AgentId = agent.Id,
                PluginName = "Process",
                IsEnabled = true,
                Configuration = new AgentPluginConfigurationDictionary { ["AllowedCommands"] = new List<string> { "git" } }
            }
        );
        agent.Plugins.Add(
            new AgentPlugin(Guid.NewGuid())
            {
                AgentId = agent.Id,
                PluginName = "WebChat",
                IsEnabled = true,
                Configuration = new AgentPluginConfigurationDictionary { ["Unused"] = "value" }
            }
        );
        agent.McpServers.Add(
            new AgentMcpServer(Guid.NewGuid())
            {
                AgentId = agent.Id,
                Name = "stdio",
                Endpoint = "npx some-server",
                TransportType = AgentMcpTransportType.Stdio,
                IsActive = true
            }
        );
        agent.McpServers.Add(
            new AgentMcpServer(Guid.NewGuid())
            {
                AgentId = agent.Id,
                Name = "http",
                Endpoint = "https://mcp.example.test",
                TransportType = AgentMcpTransportType.Http,
                IsActive = true
            }
        );

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return agent;
    }

    private IDisposable UseAgentClient(Guid? agentId)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.ClientId, AgentClientConsts.ClientId)
        };

        if (agentId.HasValue)
        {
            claims.Add(new Claim(AgentClientConsts.ClaimType, agentId.Value.ToString()));
        }

        return ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")));
    }

    [Fact]
    public async Task GetForClient_Should_Require_Agent_Identity()
    {
        var agent = await CreateAgentAsync(await CreateUserAsync());

        using (UseAgentClient(null))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(async () => await AgentAppService.GetForClientAsync(agent.Id));
        }
    }

    [Fact]
    public async Task GetForClient_Should_Reject_Other_Agent()
    {
        var userId = await CreateUserAsync();
        var agent = await CreateAgentAsync(userId);
        var otherAgent = await CreateAgentAsync(userId);

        using (UseAgentClient(otherAgent.Id))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(async () => await AgentAppService.GetForClientAsync(agent.Id));
        }
    }

    [Fact]
    public async Task GetForClient_Should_Strip_Host_Access_When_Owner_Is_Not_Granted()
    {
        var agent = await CreateAgentAsync(await CreateUserAsync());

        using (UseAgentClient(agent.Id))
        {
            var dto = await AgentAppService.GetForClientAsync(agent.Id);

            dto.Plugins.Select(x => x.PluginName).ShouldBe(new[] { "WebChat" });
            dto.McpServers.Select(x => x.Name).ShouldBe(new[] { "http" });
        }
    }

    [Fact]
    public async Task GetForClient_Should_Keep_Host_Access_When_Owner_Is_Granted()
    {
        var userId = await CreateUserAsync();
        var agent = await CreateAgentAsync(userId);

        await ServiceProvider.GetRequiredService<IPermissionManager>()
            .SetAsync(OmniAgentPermissions.AgentHostAccess, UserPermissionValueProvider.ProviderName, userId.ToString(), true);

        using (UseAgentClient(agent.Id))
        {
            var dto = await AgentAppService.GetForClientAsync(agent.Id);

            dto.Plugins.Select(x => x.PluginName).ShouldContain("Process");
            dto.McpServers.Select(x => x.Name).ShouldContain("stdio");
        }
    }

    [Fact]
    public async Task CreateAgentLogForClient_Should_Use_Caller_Agent()
    {
        var userId = await CreateUserAsync();
        var agent = await CreateAgentAsync(userId);
        var otherAgent = await CreateAgentAsync(userId);
        var message = $"log-{Guid.NewGuid():N}";

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (UseAgentClient(agent.Id))
                {
                    await ServiceProvider.GetRequiredService<IAgentLogAppService>()
                        .CreateAgentLogForClientAsync(new AgentLogUpsertDto { AgentId = otherAgent.Id, Message = message });
                }
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var log = await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>().FirstOrDefaultAsync(x => x.Message == message);

                log.ShouldNotBeNull();
                log.AgentId.ShouldBe(agent.Id);
            }
        );
    }

    [Fact]
    public async Task RefreshMcpServerToken_Should_Reject_Other_Agent()
    {
        var userId = await CreateUserAsync();
        var agent = await CreateAgentAsync(userId);
        var otherAgent = await CreateAgentAsync(userId);

        using (UseAgentClient(otherAgent.Id))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                async () => await ServiceProvider.GetRequiredService<IAgentMcpAppService>()
                    .RefreshMcpServerTokenAsync(agent.McpServers.First().Id)
            );
        }
    }

    [Fact]
    public async Task Admin_Role_Should_Receive_Host_Access_On_Seeding()
    {
        var roleRepository = ServiceProvider.GetRequiredService<IIdentityRoleRepository>();
        var role = await roleRepository.FindByNormalizedNameAsync("ADMIN");

        if (role == null)
        {
            role = new IdentityRole(Guid.NewGuid(), "admin");
            await roleRepository.InsertAsync(role, autoSave: true);
        }

        var userId = await CreateUserAsync(role.Id);

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<PermissionDataSeedContributor>().SeedAsync(new DataSeedContext())
        );

        var grant = await ServiceProvider.GetRequiredService<IPermissionManager>()
            .GetAsync(OmniAgentPermissions.AgentHostAccess, RolePermissionValueProvider.ProviderName, "admin");

        grant.IsGranted.ShouldBeTrue();

        (await ServiceProvider.GetRequiredService<AgentHostAccessChecker>().IsGrantedForUserAsync(userId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Local_Worker_Start_Should_Persist_A_New_Client_Token()
    {
        var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        hostPath.ShouldNotBeNullOrWhiteSpace();

        var agent = await CreateAgentAsync(await CreateUserAsync(), NodeKind.LocalWorker);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["LocalAgentLauncher:Enabled"] = "true",
                    ["LocalAgentLauncher:ExecutablePath"] = hostPath
                }
            )
            .Build();

        using var launcher = new LocalAgentLauncher(
            configuration,
            NullLogger<LocalAgentLauncher>.Instance,
            ServiceProvider.GetRequiredService<IStringEncryptionService>()
        );

        var agentRepository = ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();

        await WithUnitOfWorkAsync(
            async () =>
            {
                var tracked = await agentRepository.GetAsync(agent.Id);

                launcher.TryStart(tracked).ShouldBeTrue();
                launcher.TryStop(agent.Id);
            }
        );

        var reloaded = await agentRepository.GetAsync(agent.Id);

        reloaded.ClientTokenHash.ShouldNotBeNullOrWhiteSpace();
        (await ServiceProvider.GetRequiredService<AgentClientTokenResolver>().FindByTokenAsync("wrong-token")).ShouldBeNull();
    }
}