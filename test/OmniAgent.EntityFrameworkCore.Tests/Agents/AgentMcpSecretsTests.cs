using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentMcpSecretsTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string HeaderValue = "Bearer real-header-secret";
    private const string AccessToken = "real-oauth-access-token";

    private IAgentAppService AgentService => ServiceProvider.GetRequiredService<IAgentAppService>();

    private IStringEncryptionService Encryption => ServiceProvider.GetRequiredService<IStringEncryptionService>();

    private IRepository<AgentMcpServer, Guid> McpServers => ServiceProvider.GetRequiredService<IRepository<AgentMcpServer, Guid>>();

    [Fact]
    public async Task Browser_Calls_Should_Mask_Secrets_While_The_Agent_Gets_Real_Values()
    {
        var (owner, agent, server) = await CreateAgentAsync();

        using (SignIn(owner))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            AssertMasked(dto);
        }

        using (UseAgentClient(agent.Id))
        {
            var dto = await WithUnitOfWorkAsync(() => AgentService.GetForClientAsync(agent.Id));
            var clientServer = dto.McpServers.Single(x => x.Id == server.Id);

            clientServer.Headers!.Single().Value.ShouldBe(HeaderValue);
            clientServer.GetProperty<string>("OAuthAccessToken").ShouldBe(AccessToken);
        }
    }

    [Fact]
    public async Task Upsert_Should_Mask_The_Result_And_Keep_Saved_Headers_For_Masked_Or_Missing_Headers()
    {
        var (owner, agent, server) = await CreateAgentAsync();

        using (SignIn(owner))
        {
            var masked = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            var result = await WithUnitOfWorkAsync(() => AgentService.UpsertAsync(CreateUpsert(masked, server, masked.McpServers[0].Headers)));
            AssertMasked(result);
            (await McpServers.GetAsync(server.Id)).Headers!.Single().Value.ShouldBe(HeaderValue);

            await WithUnitOfWorkAsync(() => AgentService.UpsertAsync(CreateUpsert(result, server, null)));
            (await McpServers.GetAsync(server.Id)).Headers!.Single().Value.ShouldBe(HeaderValue);
        }
    }

    [Fact]
    public async Task Upsert_Should_Replace_And_Clear_Headers_When_Asked()
    {
        var (owner, agent, server) = await CreateAgentAsync();

        using (SignIn(owner))
        {
            var current = await WithUnitOfWorkAsync(() => AgentService.GetAsync(agent.Id));

            current = await WithUnitOfWorkAsync(
                () => AgentService.UpsertAsync(CreateUpsert(current, server, [new NameValueDto("Authorization", "Bearer replaced")]))
            );
            (await McpServers.GetAsync(server.Id)).Headers!.Single().Value.ShouldBe("Bearer replaced");

            await WithUnitOfWorkAsync(() => AgentService.UpsertAsync(CreateUpsert(current, server, [])));
            (await McpServers.GetAsync(server.Id)).Headers.ShouldBeEmpty();
        }
    }

    private static void AssertMasked(AgentDto dto)
    {
        var server = dto.McpServers.ShouldHaveSingleItem();

        server.Headers!.ShouldHaveSingleItem().Name.ShouldBe("Authorization");
        server.Headers![0].Value.ShouldBe(string.Empty);
        server.ExtraProperties.Keys.ShouldNotContain(x => x.StartsWith("OAuth") && x != "OAuthExpiresAt" && x != "OAuthTokenEndpoint");

        var json = JsonConvert.SerializeObject(dto);

        json.ShouldNotContain(HeaderValue);
        json.ShouldNotContain(AccessToken);
    }

    private static AgentUpsertDto CreateUpsert(AgentDto agent, AgentMcpServer server, List<NameValueDto>? headers) => new()
    {
        Id = agent.Id,
        ConcurrencyStamp = agent.ConcurrencyStamp,
        NodeId = agent.NodeId,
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
        McpServers =
        [
            new AgentMcpServerUpsertDto
            {
                Id = server.Id,
                ConcurrencyStamp = agent.McpServers[0].ConcurrencyStamp,
                Name = server.Name,
                Endpoint = server.Endpoint,
                TransportType = server.TransportType,
                IsActive = true,
                Headers = headers
            }
        ]
    };

    private async Task<(IdentityUser Owner, Agent Agent, AgentMcpServer Server)> CreateAgentAsync()
    {
        var ownerId = Guid.NewGuid();
        var owner = await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(ownerId, $"user-{ownerId:N}", $"{ownerId:N}@test.local"), autoSave: true);
        var node = await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(
            new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 10 },
            autoSave: true
        );

        var agent = new Agent(Guid.NewGuid())
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Stopped,
            UserId = owner.Id,
            NodeId = node.Id,
            ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test", MaxInputTokens = 128000, MaxOutputTokens = 8192, Temperature = 1, TopP = 1 }
        };
        var server = new AgentMcpServer(Guid.NewGuid())
        {
            AgentId = agent.Id,
            Name = "mcp",
            Endpoint = "https://mcp.example.test",
            TransportType = AgentMcpTransportType.Http,
            IsActive = true,
            Headers = [new NameValue("Authorization", HeaderValue)]
        };
        server.SetProperty("OAuthAccessToken", Encryption.Encrypt(AccessToken));
        server.SetProperty("OAuthExpiresAt", DateTime.UtcNow.AddHours(1));
        agent.McpServers.Add(server);

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return (owner, agent, server);
    }

    private IDisposable SignIn(IdentityUser user) =>
        GetRequiredService<ICurrentPrincipalAccessor>().Change(
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(AbpClaimTypes.UserId, user.Id.ToString()), new Claim(AbpClaimTypes.UserName, user.UserName)], "Test")
            )
        );

    private IDisposable UseAgentClient(Guid agentId) =>
        GetRequiredService<ICurrentPrincipalAccessor>().Change(
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(AbpClaimTypes.ClientId, AgentClientConsts.ClientId), new Claim(AgentClientConsts.ClaimType, agentId.ToString())], "Bearer")
            )
        );
}