using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AutomationAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private async Task<Agent> CreateAgentAsync()
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
        {
            await userRepository.InsertAsync(new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"), autoSave: true);
        }

        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Stopped,
            UserId = CurrentUserId,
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

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return agent;
    }

    private static AutomationSaveDto NewSaveDto(Guid agentId, string name) => new()
    {
        AgentId = agentId,
        Automation = new AutomationUpsertDto
        {
            Name = name,
            Description = "Does something useful.",
            Type = AutomationType.Manual,
            Priority = AutomationPriority.Normal,
            Status = AutomationStatus.Pending,
            StepMode = StepExecutionMode.Sequential,
            IsActive = true,
            MaxRetries = 3,
            Steps =
            [
                new AutomationStepUpsertDto
                {
                    Order = 1,
                    Name = "Say hello",
                    Description = "Greet the user.",
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            ]
        }
    };

    [Fact]
    public async Task Save_Should_Create_And_Update_Automation_And_Round_Trip_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();

            var created = await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Daily hello"));

            created.Automation.Id.ShouldNotBeNull();
            created.AgentId.ShouldBe(agent.Id);
            created.AgentName.ShouldBe(agent.Name);
            created.IsSystem.ShouldBeFalse();

            var loaded = await AutomationService.GetForEditAsync(created.Automation.Id!.Value);
            loaded.Automation.Name.ShouldBe("Daily hello");
            loaded.Automation.Steps.Count.ShouldBe(1);
            loaded.Automation.Steps[0].Name.ShouldBe("Say hello");

            loaded.Automation.Name = "Daily hello v2";
            loaded.Automation.Steps.Add(
                new AutomationStepUpsertDto
                {
                    Order = 2,
                    Name = "Say goodbye",
                    Description = "Wave.",
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            );

            var updated = await AutomationService.SaveAsync(
                new AutomationSaveDto { AgentId = loaded.AgentId, Automation = loaded.Automation }
            );

            updated.Automation.Id.ShouldBe(created.Automation.Id);
            updated.Automation.Name.ShouldBe("Daily hello v2");
            updated.Automation.Steps.Select(x => x.Name).ShouldBe(["Say hello", "Say goodbye"]);
        });
    }

    [Fact]
    public async Task Delete_Should_Remove_Automation_But_Reject_System_Automation()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

            var normal = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Removable"))).Automation.Id!.Value;

            var system = new Automation
            {
                AgentId = agent.Id,
                Name = "Chat",
                Description = "Replies to chat.",
                Type = AutomationType.EventTriggered,
                TriggerEventName = "ChatMessageReceived",
                IsSystem = true
            };
            await automationRepository.InsertAsync(system, autoSave: true);

            await Should.ThrowAsync<UserFriendlyException>(async () => await AutomationService.DeleteAsync(system.Id));
            (await automationRepository.AnyAsync(x => x.Id == system.Id)).ShouldBeTrue();

            await AutomationService.DeleteAsync(normal);
            (await automationRepository.AnyAsync(x => x.Id == normal)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task GetList_Should_Hide_System_Automations_Unless_Requested()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

            await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Visible"));
            await automationRepository.InsertAsync(
                new Automation
                {
                    AgentId = agent.Id,
                    Name = "Chat",
                    Description = "Replies to chat.",
                    Type = AutomationType.EventTriggered,
                    TriggerEventName = "ChatMessageReceived",
                    IsSystem = true
                },
                autoSave: true
            );

            var visible = await AutomationService.GetListAsync(new AutomationListRequestDto { AgentId = agent.Id });
            visible.Select(x => x.Name).ShouldBe(["Visible"]);
            visible[0].AgentName.ShouldBe(agent.Name);
            visible[0].StepCount.ShouldBe(1);

            var all = await AutomationService.GetListAsync(new AutomationListRequestDto { AgentId = agent.Id, IncludeSystem = true });
            all.Count.ShouldBe(2);
            all.ShouldContain(x => x.IsSystem && x.Name == "Chat");
        });
    }
}