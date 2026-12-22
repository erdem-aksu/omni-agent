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
using OmniAgent.Sharing;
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

public class AgentDelegationTargetResolverTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private IAgentDelegationTargetResolver Resolver => GetRequiredService<IAgentDelegationTargetResolver>();

    private IAutomationAppService AutomationService => GetRequiredService<IAutomationAppService>();

    // The test base allows everything; these tests need the real permission checks.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
    }

    [Fact]
    public async Task Own_agent_should_be_a_valid_target()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    (await Resolver.ResolveTargetAsync(scenario.Owner.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Outsider_should_not_use_the_target()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Outsider))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => Resolver.ResolveTargetAsync(scenario.Outsider.Id, scenario.Target.Id)
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Shared_agent_should_require_the_trigger_permission()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => Resolver.ResolveTargetAsync(scenario.Member.Id, scenario.Target.Id)
                    );
                }
            }
        );

        await GrantPermissionAsync(OmniAgentPermissions.Agents.TriggerShared, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    (await Resolver.ResolveTargetAsync(scenario.Member.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Revoked_share_should_invalidate_the_target()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync(ResourceCapability.Delegate));

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    (await Resolver.ResolveTargetAsync(scenario.Member.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }

                await GetRequiredService<IRepository<ResourceShare, Guid>>()
                    .DeleteAsync(x => x.ResourceType == ResourceType.Agent && x.ResourceId == scenario.Target.Id);
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => Resolver.ResolveTargetAsync(scenario.Member.Id, scenario.Target.Id)
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Share_with_delegate_should_not_need_the_trigger_permission()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync(ResourceCapability.Delegate);

                using (SignIn(scenario.Member))
                {
                    (await Resolver.ResolveTargetAsync(scenario.Member.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Target_without_a_task_received_automation_should_be_rejected()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => Resolver.EnsureCanDelegateAsync(scenario.Owner.Id, scenario.Target.Id)
                    );
                }

                await InsertAsync(
                    new Automation(Guid.NewGuid())
                    {
                        UserId = scenario.Owner.Id,
                        Steps = [new AutomationStep { Order = 1, Name = "Task", TargetAgentId = scenario.Target.Id }],
                        Name = "Agent task",
                        Description = "Runs tasks from other agents.",
                        Type = AutomationType.EventTriggered,
                        TriggerEventName = "AgentTaskReceived",
                        IsActive = true
                    }
                );

                using (SignIn(scenario.Owner))
                {
                    (await Resolver.EnsureCanDelegateAsync(scenario.Owner.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Target_with_agent_messaging_should_be_accepted_without_a_task_automation()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync(agentMessaging: true);

                using (SignIn(scenario.Owner))
                {
                    (await Resolver.EnsureCanDelegateAsync(scenario.Owner.Id, scenario.Target.Id)).Id.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Built_in_handler_should_only_exist_when_agent_messaging_is_enabled()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                (await Resolver.GetEventRunInputsAsync(scenario.Target.Id, "AgentMessageReceived")).ShouldBeEmpty();

                var messaging = await CreateScenarioAsync(agentMessaging: true);
                var input = (await Resolver.GetEventRunInputsAsync(messaging.Target.Id, "AgentMessageReceived")).ShouldHaveSingleItem();

                input.Automation.ShouldBeNull();
                input.Template.ShouldNotBeNull().Key.ShouldBe("agent-message");
                input.OwnerUserId.ShouldBe(messaging.Owner.Id);
                input.Template.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(messaging.Target.Id);
            }
        );
    }

    [Fact]
    public async Task Own_event_automation_should_replace_the_built_in_handler()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync(agentMessaging: true);
                var automation = await InsertAsync(
                    new Automation(Guid.NewGuid())
                    {
                        UserId = scenario.Owner.Id,
                        Steps = [new AutomationStep { Order = 1, Name = "Message", TargetAgentId = scenario.Target.Id }],
                        Name = "Agent message",
                        Description = "Reads messages from other agents.",
                        Type = AutomationType.EventTriggered,
                        TriggerEventName = "AgentMessageReceived",
                        IsActive = true
                    }
                );

                var resolved = (await Resolver.GetEventRunInputsAsync(scenario.Target.Id, "AgentMessageReceived")).ShouldHaveSingleItem();

                resolved.Automation.ShouldNotBeNull().Id.ShouldBe(automation.Id);
                resolved.Template.ShouldBeNull();
            }
        );
    }

    [Fact]
    public async Task Built_in_run_should_not_reference_a_stored_automation()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync(agentMessaging: true);
                var input = (await Resolver.GetEventRunInputsAsync(scenario.Target.Id, "AgentTaskReceived")).ShouldHaveSingleItem();

                using (SignIn(scenario.Owner))
                {
                    input.TriggerType = AutomationType.EventTriggered;
                    input.TriggerEventName = "AgentTaskReceived";
                    input.TriggerEventData = new Dictionary<string, string?> { ["TaskText"] = "do it" };

                    var run = await GetRequiredService<IAutomationRunStarter>().StartAsync(input);

                    run.ShouldNotBeNull();
                    run.AutomationId.ShouldBeNull();
                    run.TemplateKey.ShouldBe("agent-task");
                    run.AutomationName.ShouldBe("Agent task");
                    run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Built_in_message_run_should_carry_the_message_event_and_template()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync(agentMessaging: true);
                var input = (await Resolver.GetEventRunInputsAsync(scenario.Target.Id, "AgentMessageReceived")).ShouldHaveSingleItem();

                using (SignIn(scenario.Owner))
                {
                    input.TriggerType = AutomationType.EventTriggered;
                    input.TriggerEventName = "AgentMessageReceived";
                    input.TriggerEventData = new Dictionary<string, string?> { ["TaskText"] = "hello" };

                    var run = await GetRequiredService<IAutomationRunStarter>().StartAsync(input);

                    run.ShouldNotBeNull();
                    run.AutomationId.ShouldBeNull();
                    run.TriggerEventName.ShouldBe("AgentMessageReceived");
                    run.TemplateKey.ShouldBe("agent-message");
                    run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Delegation_target_list_should_include_agents_with_agent_messaging()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync(agentMessaging: true));
        await GrantPermissionAsync(OmniAgentPermissions.Agents.TriggerShared, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    (await AutomationService.GetDelegationTargetAgentsAsync()).ShouldHaveSingleItem().Value.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Delegation_target_list_should_include_shared_agents_with_the_trigger_permission()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync());
        await GrantPermissionAsync(OmniAgentPermissions.Agents.TriggerShared, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    (await AutomationService.GetDelegationTargetAgentsAsync()).ShouldBeEmpty();
                }

                await InsertAsync(
                    new Automation(Guid.NewGuid())
                    {
                        UserId = scenario.Owner.Id,
                        Steps = [new AutomationStep { Order = 1, Name = "Task", TargetAgentId = scenario.Target.Id }],
                        Name = "Agent task",
                        Description = "Runs tasks from other agents.",
                        Type = AutomationType.EventTriggered,
                        TriggerEventName = "AgentTaskReceived",
                        IsActive = true
                    }
                );

                using (SignIn(scenario.Member))
                {
                    (await AutomationService.GetDelegationTargetAgentsAsync()).ShouldHaveSingleItem().Value.ShouldBe(scenario.Target.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Saving_a_delegate_step_to_an_agent_without_a_task_automation_should_be_rejected()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                var automationAgent = await CreateAgentAsync(scenario.Owner.Id, scenario.Target.NodeId);

                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => AutomationService.SaveAsync(
                            new AutomationSaveDto
                            {
                                Automation = DelegatingAutomation(automationAgent.Id, scenario.Target.Id)
                            }
                        )
                    );
                }

                await InsertAsync(
                    new Automation(Guid.NewGuid())
                    {
                        UserId = scenario.Owner.Id,
                        Steps = [new AutomationStep { Order = 1, Name = "Task", TargetAgentId = scenario.Target.Id }],
                        Name = "Agent task",
                        Description = "Runs tasks from other agents.",
                        Type = AutomationType.EventTriggered,
                        TriggerEventName = "AgentTaskReceived",
                        IsActive = true
                    }
                );

                using (SignIn(scenario.Owner))
                {
                    (await AutomationService.SaveAsync(
                        new AutomationSaveDto
                        {
                            Automation = DelegatingAutomation(automationAgent.Id, scenario.Target.Id)
                        }
                    )).Steps.ShouldHaveSingleItem();
                }
            }
        );
    }

    [Fact]
    public async Task Deleted_target_should_be_rejected()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();
                await GetRequiredService<IRepository<Agent, Guid>>().DeleteAsync(scenario.Target.Id);
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Owner))
                {
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => Resolver.ResolveTargetAsync(scenario.Owner.Id, scenario.Target.Id)
                    );
                }
            }
        );
    }

    private Task GrantPermissionAsync(string permission, IdentityUser user) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                permission,
                UserPermissionValueProvider.ProviderName,
                user.Id.ToString(),
                true
            )
        );

    private IDisposable SignIn(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, user.Id.ToString()),
            new(AbpClaimTypes.UserName, user.UserName)
        };

        return GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
    }

    private Task<TEntity> InsertAsync<TEntity>(TEntity entity) where TEntity : class, IEntity<Guid> =>
        ServiceProvider.GetRequiredService<IRepository<TEntity, Guid>>().InsertAsync(entity, autoSave: true);

    private Task<IdentityUser> CreateUserAsync(Guid? roleId = null)
    {
        var id = Guid.NewGuid();
        var user = new IdentityUser(id, $"user-{id:N}", $"{id:N}@test.local");

        if (roleId.HasValue)
        {
            user.AddRole(roleId.Value);
        }

        return InsertAsync(user);
    }

    private Task<Agent> CreateAgentAsync(Guid userId, Guid nodeId, bool agentMessaging = false)
    {
        var agent = new Agent(Guid.NewGuid())
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Running,
            UserId = userId,
            NodeId = nodeId,
            ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
        };

        if (agentMessaging)
        {
            agent.Plugins.Add(
                new AgentPlugin(Guid.NewGuid())
                {
                    AgentId = agent.Id,
                    PluginName = "AgentMessaging",
                    IsEnabled = true,
                    Configuration = new()
                }
            );
        }

        return InsertAsync(agent);
    }

    private async Task<Scenario> CreateScenarioAsync(
        ResourceCapability shareCapabilities = ResourceCapability.View,
        bool agentMessaging = false)
    {
        var role = await InsertAsync(new IdentityRole(Guid.NewGuid(), $"team-{Guid.NewGuid():N}"));
        var owner = await CreateUserAsync();
        var member = await CreateUserAsync(role.Id);
        var outsider = await CreateUserAsync();

        var node = await InsertAsync(
            new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            }
        );

        var target = await CreateAgentAsync(owner.Id, node.Id, agentMessaging);

        await InsertAsync(
            new ResourceShare(Guid.NewGuid())
            {
                ResourceType = ResourceType.Agent,
                ResourceId = target.Id,
                GranteeType = GranteeType.Role,
                GranteeId = role.Id,
                Capabilities = shareCapabilities
            }
        );

        return new Scenario(owner, member, outsider, target);
    }

    private static AutomationUpsertDto DelegatingAutomation(Guid stepTargetAgentId, Guid targetAgentId) =>
        new()
        {
            Name = "Delegating automation",
            Description = "Delegates a task.",
            Type = AutomationType.Manual,
            Priority = AutomationPriority.Normal,
            Status = AutomationStatus.Pending,
            StepMode = StepExecutionMode.Sequential,
            IsActive = true,
            Steps =
            [
                new AutomationStepUpsertDto
                {
                    Order = 1,
                    TargetAgentId = stepTargetAgentId,
                    Name = "Delegate",
                    Description = "Do the thing",
                    ExecutionType = AutomationStepExecutionType.DelegateToAgent,
                    Parameters =
                    [
                        new AutomationStepParameterDto
                        {
                            Name = AutomationStepParameterNames.DelegateTargetAgentId,
                            Value = targetAgentId.ToString()
                        }
                    ]
                }
            ]
        };

    private sealed record Scenario(IdentityUser Owner, IdentityUser Member, IdentityUser Outsider, Agent Target);}