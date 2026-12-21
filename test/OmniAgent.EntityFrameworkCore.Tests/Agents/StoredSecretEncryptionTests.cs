using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class StoredSecretEncryptionTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string ApiKey = "plain-automation-api-key";
    private const string HeaderValue = "Bearer plain-mcp-token";

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    private IRepository<AgentMcpServer, Guid> McpServers => ServiceProvider.GetRequiredService<IRepository<AgentMcpServer, Guid>>();

    [Fact]
    public async Task Automation_ApiKey_Should_Be_Encrypted_At_Rest_And_Readable()
    {
        var (automation, _) = await CreateAgentAsync();

        (await ReadColumnAsync<Automation>(automation.Id, nameof(Automation.ApiKey))).ShouldStartWith("enc:");
        (await ReadColumnAsync<Automation>(automation.Id, nameof(Automation.ApiKey))).ShouldNotContain(ApiKey);
        (await Automations.GetAsync(automation.Id)).ApiKey.ShouldBe(ApiKey);
    }

    [Fact]
    public async Task Mcp_Headers_Should_Be_Encrypted_At_Rest_And_Readable()
    {
        var (_, server) = await CreateAgentAsync();

        var raw = await ReadColumnAsync<AgentMcpServer>(server.Id, nameof(AgentMcpServer.Headers));

        raw.ShouldStartWith("enc:");
        raw.ShouldNotContain("plain-mcp-token");
        var headers = (await McpServers.GetAsync(server.Id)).Headers!;
        headers.ShouldHaveSingleItem().Value.ShouldBe(HeaderValue);
    }

    [Fact]
    public async Task Plain_Text_Rows_From_Before_Encryption_Should_Still_Be_Readable()
    {
        var (automation, server) = await CreateAgentAsync();

        await WithUnitOfWorkAsync(
            async () =>
            {
                var db = await GetDbContextAsync();

#pragma warning disable EF1002
                await db.Database.ExecuteSqlRawAsync(
                    $"UPDATE \"{TableName<Automation>(db)}\" SET \"ApiKey\" = {{0}} WHERE \"Id\" = {{1}}",
                    "legacy-key",
                    automation.Id
                );
                await db.Database.ExecuteSqlRawAsync(
                    $"UPDATE \"{TableName<AgentMcpServer>(db)}\" SET \"Headers\" = {{0}} WHERE \"Id\" = {{1}}",
                    "[{\"Name\":\"Authorization\",\"Value\":\"legacy\"}]",
                    server.Id
                );
#pragma warning restore EF1002
            }
        );

        (await Automations.GetAsync(automation.Id)).ApiKey.ShouldBe("legacy-key");
        (await McpServers.GetAsync(server.Id)).Headers!.ShouldHaveSingleItem().Value.ShouldBe("legacy");
    }

    private async Task<(Automation Automation, AgentMcpServer Server)> CreateAgentAsync()
    {
        var userId = Guid.NewGuid();
        await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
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
        var automation = new Automation(Guid.NewGuid())
        {
            UserId = userId,
            Name = "api",
            Description = "api",
            Type = AutomationType.Api,
            ApiKey = ApiKey,
            Steps = [new AutomationStep { Order = 1, Name = "api", TargetAgentId = agent.Id }]
        };
        var server = new AgentMcpServer(Guid.NewGuid())
        {
            AgentId = agent.Id,
            Name = "mcp",
            Endpoint = "https://example.com/mcp",
            TransportType = AgentMcpTransportType.Http,
            IsActive = true,
            Headers = [new NameValue("Authorization", HeaderValue)]
        };
        agent.McpServers.Add(server);

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);
        await ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>().InsertAsync(automation, autoSave: true);

        return (automation, server);
    }

    private Task<OmniAgentDbContext> GetDbContextAsync() =>
        ServiceProvider.GetRequiredService<IDbContextProvider<OmniAgentDbContext>>().GetDbContextAsync();

    private static string TableName<TEntity>(OmniAgentDbContext db) => db.Model.FindEntityType(typeof(TEntity))!.GetTableName()!;

    private Task<string> ReadColumnAsync<TEntity>(Guid id, string column) =>
        WithUnitOfWorkAsync(
            async () =>
            {
                var db = await GetDbContextAsync();

#pragma warning disable EF1002
                return (await db.Database
                    .SqlQueryRaw<string>($"SELECT \"{column}\" AS \"Value\" FROM \"{TableName<TEntity>(db)}\" WHERE \"Id\" = {{0}}", id)
                    .ToListAsync()).Single();
#pragma warning restore EF1002
            }
        );
}