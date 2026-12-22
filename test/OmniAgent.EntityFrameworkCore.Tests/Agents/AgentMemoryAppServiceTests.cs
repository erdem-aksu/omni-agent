using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.Agents;

public class AgentMemoryAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private IAgentMemoryAppService MemoryService => ServiceProvider.GetRequiredService<IAgentMemoryAppService>();

    private INodeAppService NodeAppService => ServiceProvider.GetRequiredService<INodeAppService>();

    public AgentMemoryAppServiceTests()
    {
        var race = ServiceProvider.GetRequiredService<InsertRaceState>();
        race.Armed = false;
        race.Races = 0;
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        var race = new InsertRaceState();
        services.Replace(ServiceDescriptor.Singleton(race));
        services.Replace(
            ServiceDescriptor.Transient<IRepository<AgentMemory, Guid>>(provider =>
                new RacingAgentMemoryRepository(
                    provider.GetRequiredService<IDbContextProvider<OmniAgentDbContext>>(),
                    provider.GetRequiredService<IUnitOfWorkManager>(),
                    race
                )
                {
                    LazyServiceProvider = new AbpLazyServiceProvider(provider),
                    ServiceProvider = provider
                }
            )
        );
    }

    [Fact]
    public async Task Save_Get_And_Delete_Should_Round_Trip_For_The_Node_Agent()
    {
        var (agent, node) = await CreateAgentAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(
                async () =>
                {
                    await MemoryService.SaveForClientAsync(
                        new AgentMemorySaveForClientDto { Token = token, AgentId = agent.Id, Key = "project", Value = "OmniAgent" }
                    );
                    await MemoryService.SaveForClientAsync(
                        new AgentMemorySaveForClientDto { Token = token, AgentId = agent.Id, Key = "owner", Value = "Erdem" }
                    );
                    await MemoryService.SaveForClientAsync(
                        new AgentMemorySaveForClientDto { Token = token, AgentId = agent.Id, Key = "project", Value = "OmniAgent 2" }
                    );

                    var memories = await MemoryService.GetAllForClientAsync(
                        new AgentMemoryClientRequestDto { Token = token, AgentId = agent.Id }
                    );

                    memories.Count.ShouldBe(2);
                    memories.Single(x => x.Key == "project").Value.ShouldBe("OmniAgent 2");

                    await MemoryService.DeleteForClientAsync(
                        new AgentMemoryClientRequestDto { Token = token, AgentId = agent.Id, Key = "owner" }
                    );

                    (await MemoryService.GetAllForClientAsync(new AgentMemoryClientRequestDto { Token = token, AgentId = agent.Id }))
                        .ShouldHaveSingleItem()
                        .Key.ShouldBe("project");
                }
            );
        }
    }

    [Fact]
    public async Task A_Token_Of_Another_Node_Should_Be_Refused()
    {
        var (agent, _) = await CreateAgentAsync();
        var (_, otherNode) = await CreateAgentAsync();
        var otherToken = await NodeAppService.RegenerateTokenAsync(otherNode.Id);

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(
                () => Should.ThrowAsync<UserFriendlyException>(
                    () => MemoryService.GetAllForClientAsync(
                        new AgentMemoryClientRequestDto { Token = otherToken, AgentId = agent.Id }
                    )
                )
            );
        }
    }

    [Fact]
    public async Task Too_Long_Values_Should_Be_Rejected()
    {
        var (agent, node) = await CreateAgentAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(
                () => Should.ThrowAsync<UserFriendlyException>(
                    () => MemoryService.SaveForClientAsync(
                        new AgentMemorySaveForClientDto
                        {
                            Token = token,
                            AgentId = agent.Id,
                            Key = "long",
                            Value = new string('x', AgentMemoryLimits.MaxValueLength + 1)
                        }
                    )
                )
            );
        }
    }

    [Fact]
    public async Task Save_Should_Update_The_Existing_Row_For_The_Same_Key()
    {
        var (agent, node) = await CreateAgentAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);

        await WithUnitOfWorkAsync(async () =>
        {
            await ServiceProvider.GetRequiredService<IRepository<AgentMemory, Guid>>()
                .InsertAsync(
                    new AgentMemory(Guid.NewGuid()) { AgentId = agent.Id, Key = "project", Value = "before" },
                    autoSave: true
                );
        });

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(async () =>
            {
                await MemoryService.SaveForClientAsync(
                    new AgentMemorySaveForClientDto { Token = token, AgentId = agent.Id, Key = "project", Value = "after" }
                );

                var memories = await MemoryService.GetAllForClientAsync(
                    new AgentMemoryClientRequestDto { Token = token, AgentId = agent.Id }
                );

                memories.ShouldHaveSingleItem().Value.ShouldBe("after");
            });
        }
    }

    [Fact]
    public async Task Save_Should_Update_The_Row_When_A_Concurrent_Insert_Wins_The_Race()
    {
        var (agent, node) = await CreateAgentAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);
        var race = ServiceProvider.GetRequiredService<InsertRaceState>();
        race.Armed = true;

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(async () =>
            {
                await MemoryService.SaveForClientAsync(
                    new AgentMemorySaveForClientDto { Token = token, AgentId = agent.Id, Key = "project", Value = "after" }
                );

                var memories = await MemoryService.GetAllForClientAsync(
                    new AgentMemoryClientRequestDto { Token = token, AgentId = agent.Id }
                );

                memories.ShouldHaveSingleItem().Value.ShouldBe("after");
            });
        }

        race.Races.ShouldBe(1);
    }

    [Fact]
    public async Task Memory_Plugin_Should_Remember_Recall_And_Forget_Through_The_App_Service()
    {
        var (agent, node) = await CreateAgentAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);

        var kernel = new Kernel();
        kernel.Data["AgentId"] = agent.Id;

        using var storeProvider = new ServiceCollection()
            .AddSingleton<IAgentMemoryStore>(new AppServiceMemoryStore(MemoryService, token))
            .BuildServiceProvider();

        var plugin = new AgentMemoryPlugin { LazyServiceProvider = new AbpLazyServiceProvider(storeProvider) };

        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Kernel = kernel,
                Definition = null!,
                Configuration = new AgentPluginConfigurationDictionary()
            }
        );

        using (UseAgentClient(agent.Id))
        {
            await WithUnitOfWorkAsync(async () => (await plugin.RememberAsync("project", "OmniAgent")).ShouldContain("project"));

            await WithUnitOfWorkAsync(async () => (await plugin.RecallAsync()).ShouldBe("- project: OmniAgent"));

            await WithUnitOfWorkAsync(async () => await plugin.RememberAsync("project", "OmniAgent 2"));

            await WithUnitOfWorkAsync(async () => (await plugin.RecallAsync()).ShouldBe("- project: OmniAgent 2"));

            await WithUnitOfWorkAsync(async () => (await plugin.ForgetAsync("project")).ShouldContain("project"));

            await WithUnitOfWorkAsync(async () => (await plugin.RecallAsync()).ShouldBe("No memories yet."));
        }
    }

    private async Task<(Agent Agent, Node Node)> CreateAgentAsync()
    {
        var node = await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>()
            .InsertAsync(new Node(Guid.NewGuid()) { Name = $"node-{Guid.NewGuid():N}", Kind = NodeKind.LocalWorker }, autoSave: true);

        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();
        var userId = Guid.NewGuid();
        await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);

        var agent = await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>()
            .InsertAsync(
                new Agent(Guid.NewGuid())
                {
                    Name = $"agent-{Guid.NewGuid():N}",
                    Version = "1.0.0",
                    UserId = userId,
                    NodeId = node.Id,
                    ModelConfig = new AgentModelConfig(Guid.NewGuid()) { Type = "test", Model = "test" }
                },
                autoSave: true
            );

        return (agent, node);
    }

    private IDisposable UseAgentClient(Guid agentId) =>
        ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(
                new ClaimsPrincipal(
                    new ClaimsIdentity(
                        [
                            new Claim(AbpClaimTypes.ClientId, AgentClientConsts.ClientId),
                            new Claim(AgentClientConsts.ClaimType, agentId.ToString())
                        ],
                        "Test"
                    )
                )
            );

    private sealed class InsertRaceState
    {
        public bool Armed { get; set; }

        public int Races { get; set; }
    }

    private sealed class RacingAgentMemoryRepository(
        IDbContextProvider<OmniAgentDbContext> dbContextProvider,
        IUnitOfWorkManager unitOfWorkManager,
        InsertRaceState race)
        : EfCoreRepository<OmniAgentDbContext, AgentMemory, Guid>(dbContextProvider)
    {
        public override async Task<AgentMemory> InsertAsync(
            AgentMemory entity,
            bool autoSave = false,
            CancellationToken cancellationToken = default)
        {
            if (race.Armed)
            {
                race.Armed = false;
                race.Races++;

                using var unitOfWork = unitOfWorkManager.Begin(requiresNew: true);
                var dbContext = await GetDbContextAsync();
                await dbContext.AgentMemories.AddAsync(
                    new AgentMemory(Guid.NewGuid()) { AgentId = entity.AgentId, Key = entity.Key, Value = "raced" },
                    cancellationToken
                );
                await dbContext.SaveChangesAsync(cancellationToken);
                await unitOfWork.CompleteAsync();
            }

            return await base.InsertAsync(entity, autoSave, cancellationToken);
        }
    }

    private sealed class AppServiceMemoryStore(IAgentMemoryAppService memoryService, string token) : IAgentMemoryStore
    {
        public async Task<List<AgentMemoryEntry>> GetAllAsync(Guid agentId) =>
            (await memoryService.GetAllForClientAsync(new AgentMemoryClientRequestDto { Token = token, AgentId = agentId }))
            .Select(x => new AgentMemoryEntry(x.Key, x.Value, x.UpdatedAtUtc))
            .ToList();

        public Task SaveAsync(Guid agentId, string key, string value) =>
            memoryService.SaveForClientAsync(
                new AgentMemorySaveForClientDto { Token = token, AgentId = agentId, Key = key, Value = value }
            );

        public Task DeleteAsync(Guid agentId, string key) =>
            memoryService.DeleteForClientAsync(new AgentMemoryClientRequestDto { Token = token, AgentId = agentId, Key = key });
    }
}