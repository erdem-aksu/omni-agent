using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentMemoryAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IAgentMemoryAppService MemoryService => ServiceProvider.GetRequiredService<IAgentMemoryAppService>();

    private INodeAppService NodeAppService => ServiceProvider.GetRequiredService<INodeAppService>();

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
}