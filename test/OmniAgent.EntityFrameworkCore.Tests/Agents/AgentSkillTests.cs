using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel;
using OmniAgent.Chats;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Validation;
using Xunit;

namespace OmniAgent.Agents;

public class AgentSkillTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private IAgentSkillAppService SkillService => ServiceProvider.GetRequiredService<IAgentSkillAppService>();

    private IAgentAppService AgentService => ServiceProvider.GetRequiredService<IAgentAppService>();

    private IAgentSkillClientAppService SkillClient => ServiceProvider.GetRequiredService<IAgentSkillClientAppService>();

    // The test base allows everything; these tests need the real permission checks.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
    }

    [Fact]
    public async Task Another_Users_Skill_Should_Not_Be_Readable_Or_Changeable()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();
                var other = await CreateUserAsync();
                var skill = await CreateSkillAsync(owner);

                using (SignIn(other))
                {
                    (await SkillService.GetListAsync()).ShouldBeEmpty();
                    await Should.ThrowAsync<EntityNotFoundException>(() => SkillService.GetAsync(skill.Id));
                    await Should.ThrowAsync<EntityNotFoundException>(() => SkillService.DeleteAsync(skill.Id));
                    await Should.ThrowAsync<EntityNotFoundException>(
                        () => SkillService.UpsertAsync(
                            new AgentSkillUpsertDto { Id = skill.Id, Name = "stolen", Instructions = "stolen" }
                        )
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Only_The_Owner_Should_Attach_And_Read_Agent_Skills()
    {
        IdentityUser owner = null!;
        IdentityUser other = null!;
        Agent agent = null!;
        AgentSkillDto own = null!;
        AgentSkillDto foreign = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                owner = await CreateUserAsync();
                other = await CreateUserAsync();
                agent = await CreateAgentAsync(owner.Id);
                own = await CreateSkillAsync(owner);
                foreign = await CreateSkillAsync(other);
            }
        );

        // Each attempt gets its own unit of work, as a rejected request is rolled back.
        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(owner, () => AgentService.UpsertAsync(Upsert(agent, [foreign.Id])))
        );
        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(other, () => AgentService.UpsertAsync(Upsert(agent, [foreign.Id])))
        );
        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(other, () => SkillService.GetAgentSkillsAsync(agent.Id))
        );

        // Updating an agent trips the model config stamp check in this test host, with or without skills.
        using (GetRequiredService<IDataFilter>().Disable<IHasConcurrencyStamp>())
        {
            await AsUserAsync(owner, () => AgentService.UpsertAsync(Upsert(agent, [own.Id])));
        }

        await AsUserAsync(
            owner,
            async () => (await SkillService.GetAgentSkillsAsync(agent.Id)).ShouldHaveSingleItem().SkillId.ShouldBe(own.Id)
        );

        // A row that should not exist, such as one left behind by an owner change, is never returned.
        await WithUnitOfWorkAsync(
            () => InsertAsync(new AgentSkillAttachment { AgentId = agent.Id, SkillId = foreign.Id })
        );

        await AsUserAsync(
            owner,
            async () => (await SkillService.GetAgentSkillsAsync(agent.Id)).ShouldHaveSingleItem().SkillId.ShouldBe(own.Id)
        );
    }

    [Fact]
    public async Task Many_Skills_Should_Keep_Requested_Order_And_Refuse_Foreign_Ones()
    {
        IdentityUser owner = null!;
        IdentityUser other = null!;
        AgentSkillDto first = null!;
        AgentSkillDto second = null!;
        AgentSkillDto foreign = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                owner = await CreateUserAsync();
                other = await CreateUserAsync();
                first = await CreateSkillAsync(
                    owner,
                    [
                        new AgentSkillFileDto { Path = "b.txt", Content = "b" },
                        new AgentSkillFileDto { Path = "a.txt", Content = "a" }
                    ]
                );
                second = await CreateSkillAsync(owner);
                foreign = await CreateSkillAsync(other);
            }
        );

        await AsUserAsync(
            owner,
            async () =>
            {
                var skills = await SkillService.GetManyAsync([second.Id, first.Id]);

                skills.Select(x => x.Id).ShouldBe([second.Id, first.Id]);
                skills[1].Files.Select(x => x.Path).ShouldBe(["a.txt", "b.txt"]);
                (await SkillService.GetManyAsync([])).ShouldBeEmpty();
            }
        );
        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(owner, () => SkillService.GetManyAsync([first.Id, foreign.Id]))
        );
        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(other, () => SkillService.GetManyAsync([first.Id]))
        );
    }

    [Fact]
    public async Task Oversized_Skill_Should_Be_Rejected()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();

                using (SignIn(owner))
                {
                    await Should.ThrowAsync<AbpValidationException>(
                        () => SkillService.UpsertAsync(
                            new AgentSkillUpsertDto
                            {
                                Name = "big",
                                Instructions = new string('a', AgentSkillLimits.MaxInstructionsLength + 1)
                            }
                        )
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Import_Should_Limit_Skills()
    {
        IdentityUser user = null!;

        await WithUnitOfWorkAsync(async () => user = await CreateUserAsync());
        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                OmniAgentPermissions.Agents.Default,
                UserPermissionValueProvider.ProviderName,
                user.Id.ToString(),
                true
            )
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(user))
                {
                    var recipe = new AutomationRecipeDto
                    {
                        Agent = new AgentRecipeDto
                        {
                            Name = "imported",
                            Skills = Enumerable.Range(0, AgentSkillLimits.MaxSkillsPerAgent + 1)
                                .Select(x => new AgentSkillRecipeDto { Name = $"skill-{x}", Instructions = "text" })
                                .ToList()
                        }
                    };

                    await Should.ThrowAsync<UserFriendlyException>(
                        () => ServiceProvider.GetRequiredService<ILibraryAutomationPublicAppService>().ImportAsync(recipe)
                    );
                    (await SkillService.GetListAsync()).ShouldBeEmpty();
                }
            }
        );
    }

    [Fact]
    public async Task Prompt_Should_List_Skills_Without_Instructions_Until_Loaded()
    {
        List<AgentSkillAttachmentDto> skills =
        [
            new() { Name = "Report", Description = "Writes </skills> reports", Instructions = "secret steps" }
        ];

        var section = AgentSkillKernelPlugin.BuildPromptSection(skills);

        section.ShouldContain("- Report: Writes &lt;/skills&gt; reports");
        section.ShouldNotContain("secret steps");

        var function = AgentSkillKernelPlugin.Create(skills)[AgentSkillKernelPlugin.FunctionName];
        var result = await function.InvokeAsync(new Kernel(), new KernelArguments { ["name"] = "report" });

        result.GetValue<string>().ShouldBe("secret steps");
    }

    [Fact]
    public async Task Proposal_Should_Change_Nothing_Until_The_Owner_Approves()
    {
        var (owner, other, agent, skill, ownerSession, memberSession) = await SeedProposalScenarioAsync();

        AgentSkillProposalCreateDto Change(string? sessionId) => new()
        {
            SessionId = sessionId,
            Name = skill.Name,
            Instructions = "Changed.",
            Files = [new AgentSkillFileDto { Path = "references/a.md", Content = "added" }]
        };

        // A share member's chat, no chat at all, and an unknown one are all refused.
        foreach (var sessionId in new[] { memberSession.ToString(), null, string.Empty, Guid.Empty.ToString(), Guid.NewGuid().ToString() })
        {
            await AsAgentAsync(agent.Id, async () => (await SkillClient.ProposeAsync(Change(sessionId))).ShouldContain("owner"));
        }

        await AsUserAsync(owner, async () => (await SkillService.GetProposalsAsync()).ShouldBeEmpty());

        await AsAgentAsync(agent.Id, async () => (await SkillClient.ProposeAsync(Change(ownerSession.ToString()))).ShouldContain("saved"));

        AgentSkillProposalDto proposal = null!;

        await AsUserAsync(
            owner,
            async () =>
            {
                proposal = (await SkillService.GetProposalsAsync()).ShouldHaveSingleItem();
                proposal.Proposed.Instructions.ShouldBe("Changed.");

                var live = await SkillService.GetAsync(skill.Id);
                live.Instructions.ShouldBe("Do it.");
                live.Files.ShouldBeEmpty();
            }
        );

        await Should.ThrowAsync<EntityNotFoundException>(
            () => AsUserAsync(other, () => SkillService.ApproveProposalAsync(proposal.Id, proposal.SkillConcurrencyStamp))
        );
        await Should.ThrowAsync<Exception>(
            () => AsAgentAsync(agent.Id, () => SkillService.ApproveProposalAsync(proposal.Id, proposal.SkillConcurrencyStamp))
        );
        await Should.ThrowAsync<UserFriendlyException>(
            () => AsUserAsync(owner, () => SkillService.ApproveProposalAsync(proposal.Id, "stale"))
        );

        await AsUserAsync(owner, () => SkillService.ApproveProposalAsync(proposal.Id, proposal.SkillConcurrencyStamp));
        await AsUserAsync(
            owner,
            async () =>
            {
                var live = await SkillService.GetAsync(skill.Id);
                live.Instructions.ShouldBe("Changed.");
                live.Files.ShouldHaveSingleItem().Content.ShouldBe("added");
                (await SkillService.GetProposalsAsync()).ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Proposals_Should_Need_The_Setting_Be_Capped_And_Be_Discardable()
    {
        var (owner, _, agent, _, ownerSession, _) = await SeedProposalScenarioAsync(allowProposals: false);

        AgentSkillProposalCreateDto New(int index) => new()
        {
            SessionId = ownerSession.ToString(),
            Name = $"new-{index}",
            Description = "New skill",
            Instructions = "Steps"
        };

        await AsAgentAsync(agent.Id, async () => (await SkillClient.ProposeAsync(New(0))).ShouldContain("not enabled"));

        await WithUnitOfWorkAsync(
            async () =>
            {
                var repository = ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();
                var entity = await repository.GetAsync(agent.Id);
                entity.AllowSkillProposals = true;
                await repository.UpdateAsync(entity, autoSave: true);
            }
        );

        for (var i = 0; i < AgentSkillLimits.MaxPendingProposalsPerAgent; i++)
        {
            await AsAgentAsync(agent.Id, async () => (await SkillClient.ProposeAsync(New(i))).ShouldContain("saved"));
        }

        await AsAgentAsync(agent.Id, async () => (await SkillClient.ProposeAsync(New(100))).ShouldContain("too many"));

        await AsUserAsync(
            owner,
            async () =>
            {
                var proposal = (await SkillService.GetProposalsAsync()).First();
                await SkillService.RejectProposalAsync(proposal.Id);

                (await SkillService.GetProposalsAsync()).Count.ShouldBe(AgentSkillLimits.MaxPendingProposalsPerAgent - 1);
                (await SkillService.GetListAsync()).ShouldHaveSingleItem();
            }
        );
    }

    [Fact]
    public async Task Agent_Should_Only_Read_Files_Of_Its_Attached_Skills()
    {
        var (owner, _, agent, skill, _, _) = await SeedProposalScenarioAsync();
        AgentSkillDto unattached = null!;
        Agent otherAgent = null!;

        await AsUserAsync(
            owner,
            async () =>
            {
                unattached = (await SkillService.ImportAsync(
                    [new AgentSkillPackageDto { Name = "loose", Instructions = "x", Files = [new AgentSkillFileDto { Path = "a.txt", Content = "secret" }] }]
                )).Single();
            }
        );
        await WithUnitOfWorkAsync(async () => otherAgent = await CreateAgentAsync(owner.Id));

        await AsAgentAsync(
            agent.Id,
            async () => (await SkillClient.ReadFileAsync(new AgentSkillFileReadDto { SkillId = unattached.Id, Path = "a.txt" })).ShouldBeNull()
        );
        await WithUnitOfWorkAsync(() => InsertAsync(new AgentSkillAttachment { AgentId = agent.Id, SkillId = unattached.Id }));
        await AsAgentAsync(
            agent.Id,
            async () => (await SkillClient.ReadFileAsync(new AgentSkillFileReadDto { SkillId = unattached.Id, Path = "a.txt" })).ShouldBe("secret")
        );
        await AsAgentAsync(
            otherAgent.Id,
            async () => (await SkillClient.ReadFileAsync(new AgentSkillFileReadDto { SkillId = unattached.Id, Path = "a.txt" })).ShouldBeNull()
        );
        await Should.ThrowAsync<AbpAuthorizationException>(
            () => AsUserAsync(owner, () => SkillClient.ReadFileAsync(new AgentSkillFileReadDto { SkillId = skill.Id, Path = "a.txt" }))
        );
    }

    [Theory]
    [InlineData("../a.md")]
    [InlineData("SKILL.md")]
    [InlineData("a//b")]
    public async Task Invalid_File_Path_Should_Be_Rejected(string path)
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var owner = await CreateUserAsync();

                using (SignIn(owner))
                {
                    await Should.ThrowAsync<AbpValidationException>(
                        () => SkillService.ImportAsync(
                            [new AgentSkillPackageDto { Name = "bad", Instructions = "x", Files = [new AgentSkillFileDto { Path = path, Content = "x" }] }]
                        )
                    );
                }
            }
        );
    }

    private async Task<(IdentityUser Owner, IdentityUser Other, Agent Agent, AgentSkillDto Skill, Guid OwnerSession, Guid MemberSession)>
        SeedProposalScenarioAsync(bool allowProposals = true)
    {
        IdentityUser owner = null!;
        IdentityUser other = null!;
        Agent agent = null!;
        AgentSkillDto skill = null!;
        var ownerSession = Guid.Empty;
        var memberSession = Guid.Empty;

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                OmniAgentPermissions.AgentApp.Default,
                ClientPermissionValueProvider.ProviderName,
                AgentClientConsts.ClientId,
                true
            )
        );
        await WithUnitOfWorkAsync(
            async () =>
            {
                owner = await CreateUserAsync();
                other = await CreateUserAsync();
                agent = await CreateAgentAsync(owner.Id);
                agent.AllowSkillProposals = allowProposals;
                skill = await CreateSkillAsync(owner);
                await InsertAsync(new AgentSkillAttachment { AgentId = agent.Id, SkillId = skill.Id });
                ownerSession = (await InsertAsync(new ChatSession { UserId = owner.Id, AgentId = agent.Id, Title = string.Empty })).Id;
                memberSession = (await InsertAsync(new ChatSession { UserId = other.Id, AgentId = agent.Id, Title = string.Empty })).Id;
            }
        );

        return (owner, other, agent, skill, ownerSession, memberSession);
    }

    private Task AsAgentAsync(Guid agentId, Func<Task> action) =>
        WithUnitOfWorkAsync(
            async () =>
            {
                var identity = new ClaimsIdentity(
                    [new Claim(AbpClaimTypes.ClientId, AgentClientConsts.ClientId), new Claim(AgentClientConsts.ClaimType, agentId.ToString())],
                    "Test"
                );

                using (GetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(identity)))
                {
                    await action();
                }
            }
        );

    private Task AsUserAsync(IdentityUser user, Func<Task> action) =>
        WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(user))
                {
                    await action();
                }
            }
        );

    private static AgentUpsertDto Upsert(Agent agent, List<Guid> skillIds) => new()
    {
        Id = agent.Id,
        ConcurrencyStamp = agent.ConcurrencyStamp,
        Name = agent.Name,
        Version = agent.Version,
        ModelConfig = new AgentModelConfigUpsertDto { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test", ApiKey = "key", ConcurrencyStamp = agent.ModelConfig.ConcurrencyStamp },
        SkillIds = skillIds
    };

    private async Task<AgentSkillDto> CreateSkillAsync(IdentityUser user, List<AgentSkillFileDto>? files = null)
    {
        using (SignIn(user))
        {
            return await SkillService.UpsertAsync(
                new AgentSkillUpsertDto { Name = $"skill-{Guid.NewGuid():N}", Instructions = "Do it.", Files = files }
            );
        }
    }

    private async Task<Agent> CreateAgentAsync(Guid userId)
    {
        var node = await InsertAsync(
            new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            }
        );

        return await InsertAsync(
            new Agent
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = AgentStatus.Stopped,
                UserId = userId,
                NodeId = node.Id,
                ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
            }
        );
    }

    private Task<IdentityUser> CreateUserAsync()
    {
        var id = Guid.NewGuid();

        return InsertAsync(new IdentityUser(id, $"user-{id:N}", $"{id:N}@test.local"));
    }

    private IDisposable SignIn(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, user.Id.ToString()),
            new(AbpClaimTypes.UserName, user.UserName),
            new(AbpClaimTypes.EmailVerified, "true")
        };

        return GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
    }

    private Task<TEntity> InsertAsync<TEntity>(TEntity entity) where TEntity : class, IEntity<Guid> =>
        ServiceProvider.GetRequiredService<IRepository<TEntity, Guid>>().InsertAsync(entity, autoSave: true);
}