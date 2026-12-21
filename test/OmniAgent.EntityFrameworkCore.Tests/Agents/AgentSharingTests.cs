using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Localization;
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

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentSharingTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string HostPluginName = "Process";

    private IAgentAppService AgentService => ServiceProvider.GetRequiredService<IAgentAppService>();

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private IChatSessionAppService ChatService => ServiceProvider.GetRequiredService<IChatSessionAppService>();

    private IResourceShareAppService ShareService => ServiceProvider.GetRequiredService<IResourceShareAppService>();

    // The test base allows everything; these tests need the real permission checks.
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
    }

    [Fact]
    public async Task Member_Should_See_And_Chat_With_A_Shared_Agent()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    var agents = await AgentService.GetGridPagedListAsync(new AgentGridPagedResultRequestDto());
                    var shared = agents.Data.ShouldHaveSingleItem();

                    shared.Id.ShouldBe(scenario.Agent.Id);
                    shared.IsShared.ShouldBeTrue();
                    shared.UserEmail.ShouldBeNull();
                    shared.ServerName.ShouldBeNull();
                    shared.ModelConfigType.ShouldBeNull();
                    shared.ModelConfigModel.ShouldBeNull();
                    shared.PluginsCount.ShouldBe(0);
                    shared.McpServersCount.ShouldBe(0);

                    var automations = await AutomationService.GetPagedListAsync(new AutomationListRequestDto());
                    automations.Items.ShouldBeEmpty();
                    (await AutomationService.GetTargetAgentSelectListAsync(new GridPagedResultRequestDto())).Total.ShouldBe(0);

                    (await ChatService.GetChatableAgentsAsync()).ShouldHaveSingleItem().IsShared.ShouldBeTrue();

                    var session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));

                    (await ChatService.GetPendingUserMessagesAsync()).ShouldHaveSingleItem();
                }
            }
        );
    }

    [Fact]
    public async Task Member_Should_Need_The_Trigger_Permission_To_Run_Shared_Automations()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => TriggerAsync(scenario));
                }
            }
        );

        await GrantPermissionAsync(OmniAgentPermissions.Agents.TriggerShared, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    await TriggerAsync(scenario);
                }

                using (SignIn(scenario.Outsider))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => TriggerAsync(scenario));
                }
            }
        );
    }

    [Fact]
    public async Task Shared_Chat_Should_Need_Only_The_Share_While_Triggering_Needs_The_Trigger_Permission()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    var session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));
                    await Should.ThrowAsync<EntityNotFoundException>(() => TriggerAsync(scenario));
                }
            }
        );

        await GrantPermissionAsync(OmniAgentPermissions.Agents.TriggerShared, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    var session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));
                    await TriggerAsync(scenario);
                }
            }
        );
    }

    [Fact]
    public async Task Appended_Messages_Should_Always_Be_User_Messages()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    var session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    var message = UserMessage(session.Id);
                    message.Role = ChatMessageRole.Assistant;

                    var saved = await ChatService.AppendMessageAsync(message);

                    saved.Role.ShouldBe(ChatMessageRole.User);
                    saved.DeliveredAt.ShouldBeNull();
                }
            }
        );
    }

    [Fact]
    public async Task Share_Options_Should_List_Own_And_Shared_Roles()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                var otherRole = await InsertAsync(new IdentityRole(Guid.NewGuid(), $"other-{Guid.NewGuid():N}"));
                var teamUser = await CreateUserAsync(otherRole.Id);
                var teamAgent = await CreateAgentAsync(teamUser.Id, scenario.Agent.NodeId);

                using (SignIn(scenario.Owner))
                {
                    var options = await ShareService.GetOptionsAsync(Request(scenario.Agent.Id));
                    options.Grantees.Where(x => x.GranteeType == GranteeType.Role)
                        .ShouldHaveSingleItem().GranteeId.ShouldBe(scenario.Role.Id);
                }

                using (SignIn(teamUser))
                {
                    var options = await ShareService.GetOptionsAsync(Request(teamAgent.Id));
                    options.Grantees.Where(x => x.GranteeType == GranteeType.Role)
                        .ShouldHaveSingleItem().GranteeId.ShouldBe(otherRole.Id);

                    await ShareService.GrantAsync(
                        new ResourceShareGrantDto
                        {
                            ResourceType = ResourceType.Agent,
                            ResourceId = teamAgent.Id,
                            GranteeType = GranteeType.Role,
                            GranteeId = otherRole.Id,
                            Capabilities = ResourceCapability.View
                        }
                    );

                    (await ShareService.GetListAsync(Request(teamAgent.Id))).ShouldHaveSingleItem().GranteeId.ShouldBe(otherRole.Id);
                }
            }
        );
    }

    [Fact]
    public async Task Revoked_Share_Should_Stop_The_Agent_From_Being_Used_In_The_Session()
    {
        Scenario scenario = null!;
        ChatSessionDto memberSession = null!;
        ChatSessionDto ownerSession = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    memberSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                using (SignIn(scenario.Owner))
                {
                    ownerSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                (await IsUsableAsync(memberSession.Id, scenario.Agent.Id)).ShouldBeTrue();
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Owner))
                {
                    foreach (var share in await ShareService.GetListAsync(Request(scenario.Agent.Id)))
                    {
                        await ShareService.RevokeAsync(share.Id);
                    }
                }
            }
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                (await IsUsableAsync(memberSession.Id, scenario.Agent.Id)).ShouldBeFalse();
                (await IsUsableAsync(ownerSession.Id, scenario.Agent.Id)).ShouldBeTrue();
                (await IsUsableAsync(Guid.NewGuid(), scenario.Agent.Id)).ShouldBeFalse();
            }
        );
    }

    private Task<bool> IsUsableAsync(Guid sessionId, Guid agentId) =>
        GetRequiredService<ChatSessionAgentAccessChecker>().IsAgentUsableInSessionAsync(sessionId, agentId);

    [Fact]
    public async Task Chat_Histories_Should_Stay_Private()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                ChatSessionDto ownerSession;
                ChatSessionDto memberSession;

                using (SignIn(scenario.Owner))
                {
                    ownerSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                using (SignIn(scenario.Member))
                {
                    memberSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });

                    (await ChatService.GetPagedListAsync(new ChatSessionListRequestDto())).Items.ShouldHaveSingleItem().Id.ShouldBe(memberSession.Id);
                    await Should.ThrowAsync<EntityNotFoundException>(() => ChatService.GetAsync(ownerSession.Id));
                    await Should.ThrowAsync<EntityNotFoundException>(() => ChatService.AppendMessageAsync(UserMessage(ownerSession.Id)));
                }

                using (SignIn(scenario.Owner))
                {
                    (await ChatService.GetPagedListAsync(new ChatSessionListRequestDto())).Items.ShouldHaveSingleItem().Id.ShouldBe(ownerSession.Id);
                    await Should.ThrowAsync<EntityNotFoundException>(() => ChatService.GetAsync(memberSession.Id));
                }
            }
        );
    }

    [Fact]
    public async Task Member_Should_Not_Manage_A_Shared_Agent()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                var agentId = scenario.Agent.Id;
                var automationId = scenario.Automation.Id;

                using (SignIn(scenario.Member))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.GetAsync(agentId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.DeleteAsync(agentId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.StartAgentAsync(agentId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.StopAgentAsync(agentId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AgentService.UpgradeAgentVersionAsync(agentId));
                    await Should.ThrowAsync<AbpAuthorizationException>(() => AgentService.RegenerateClientTokenAsync(agentId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.GetForEditAsync(automationId));
                    await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.DeleteAsync(automationId));
                    await Should.ThrowAsync<EntityNotFoundException>(
                        () => AutomationService.SaveAsync(
                            new AutomationSaveDto { Automation = ValidAutomation(automationId, agentId) }
                        )
                    );
                    await Should.ThrowAsync<AbpAuthorizationException>(() => ShareService.GetListAsync(Request(agentId)));
                    await Should.ThrowAsync<AbpAuthorizationException>(
                        () => ShareService.GrantAsync(
                            new ResourceShareGrantDto
                            {
                                ResourceType = ResourceType.Agent,
                                ResourceId = agentId,
                                GranteeType = GranteeType.Role,
                                GranteeId = Guid.NewGuid(),
                                Capabilities = ResourceCapability.View
                            }
                        )
                    );
                    await Should.ThrowAsync<AbpAuthorizationException>(
                        () => ServiceProvider.GetRequiredService<ILibraryAutomationPublicAppService>().ExportAsync(agentId)
                    );
                    await Should.ThrowAsync<AbpAuthorizationException>(
                        () => ServiceProvider.GetRequiredService<IApprovalAppService>().GetPendingGridPagedListAsync(new GridPagedResultRequestDto())
                    );
                    await Should.ThrowAsync<UserFriendlyException>(
                        () => ServiceProvider.GetRequiredService<IApprovalAppService>()
                            .DecideAsync(new ApprovalDecideDto { Id = Guid.NewGuid(), Approved = true })
                    );

                    var logs = await ServiceProvider.GetRequiredService<IAgentLogAppService>()
                        .GetLogsGridPagedListAsync(agentId, new GridPagedResultRequestDto());
                    logs.Total.ShouldBe(0);
                }
            }
        );
    }

    [Fact]
    public async Task Administrator_Should_Manage_Shares_Of_Another_Users_Agent()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync());
        await GrantPermissionAsync(OmniAgentPermissions.Agents.Upsert, scenario.Outsider);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Outsider))
                {
                    (await ShareService.GetOptionsAsync(Request(scenario.Agent.Id))).Grantees.ShouldNotBeEmpty();

                    await ShareService.GrantAsync(
                        new ResourceShareGrantDto
                        {
                            ResourceType = ResourceType.Agent,
                            ResourceId = scenario.Agent.Id,
                            GranteeType = GranteeType.User,
                            GranteeId = scenario.Outsider.Id,
                            Capabilities = ResourceCapability.View
                        }
                    );
                }
            }
        );
    }

    [Fact]
    public async Task Automation_List_For_Agent_Should_Respect_Ownership_Unless_The_User_Manages_Agents()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync());

        await WithUnitOfWorkAsync(async () =>
        {
            using (SignIn(scenario.Owner))
            {
                (await AutomationService.GetForAgentAsync(scenario.Agent.Id))
                    .ShouldHaveSingleItem().Id.ShouldBe(scenario.Automation.Id);
            }

            using (SignIn(scenario.Outsider))
            {
                (await AutomationService.GetForAgentAsync(scenario.Agent.Id)).ShouldBeEmpty();
            }
        });

        await GrantPermissionAsync(OmniAgentPermissions.Agents.Default, scenario.Outsider);

        await WithUnitOfWorkAsync(async () =>
        {
            using (SignIn(scenario.Outsider))
            {
                (await AutomationService.GetForAgentAsync(scenario.Agent.Id))
                    .ShouldHaveSingleItem().Id.ShouldBe(scenario.Automation.Id);
            }
        });
    }

    [Fact]
    public async Task Rerun_Should_Report_When_The_Automation_Owner_Cannot_Run_A_Target_Agent()
    {
        Scenario scenario = null!;

        await WithUnitOfWorkAsync(async () => scenario = await CreateScenarioAsync());

        await WithUnitOfWorkAsync(async () =>
        {
            var automation = await InsertAsync(
                new Automation(Guid.NewGuid())
                {
                    UserId = scenario.Member.Id,
                    Name = "Member automation",
                    Description = "Targets an agent shared without the run capability.",
                    Type = AutomationType.Manual,
                    IsActive = true,
                    Steps = [new AutomationStep { Order = 1, Name = "Run", TargetAgentId = scenario.Agent.Id }]
                }
            );

            var run = await InsertAsync(
                new AutomationRun(Guid.NewGuid())
                {
                    AutomationId = automation.Id,
                    OwnerUserId = scenario.Member.Id,
                    AutomationName = automation.Name,
                    TriggerType = AutomationType.Manual,
                    Status = AutomationRunStatus.Failed
                }
            );

            using (SignIn(scenario.Member))
            {
                var exception = await Should.ThrowAsync<UserFriendlyException>(
                    async () => await AutomationService.RerunAsync(run.Id)
                );

                exception.Message.ShouldBe(
                    ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>()["AutomationOwnerCannotAccessTargetAgent"]
                );
            }
        });
    }

    [Fact]
    public async Task Outsider_Should_Have_No_Access()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Outsider))
                {
                    await ShouldHaveNoAccessAsync(scenario);
                }
            }
        );
    }

    [Fact]
    public async Task Removing_The_Share_Should_Revoke_Access()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                ChatSessionDto session;

                using (SignIn(scenario.Member))
                {
                    session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));
                }

                using (SignIn(scenario.Owner))
                {
                    foreach (var share in await ShareService.GetListAsync(Request(scenario.Agent.Id)))
                    {
                        await ShareService.RevokeAsync(share.Id);
                    }
                }

                using (SignIn(scenario.Member))
                {
                    await ShouldHaveNoAccessAsync(scenario);
                    await Should.ThrowAsync<UserFriendlyException>(() => ChatService.AppendMessageAsync(UserMessage(session.Id)));
                    (await ChatService.GetPendingUserMessagesAsync()).ShouldBeEmpty();
                }
            }
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Host_Access_Agent_Should_Require_Host_Access_Permission(bool useStdioMcpServer)
    {
        Scenario scenario = null!;
        ChatSessionDto session = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                if (useStdioMcpServer)
                {
                    await InsertAsync(
                        new AgentMcpServer
                        {
                            AgentId = scenario.Agent.Id,
                            Name = "local",
                            Endpoint = "npx server",
                            TransportType = AgentMcpTransportType.Stdio,
                            IsActive = true
                        }
                    );
                }
                else
                {
                    await InsertPluginAsync(scenario.Agent.Id, HostPluginName);
                }

                using (SignIn(scenario.Member))
                {
                    await ShouldHaveNoAccessAsync(scenario);
                    await Should.ThrowAsync<UserFriendlyException>(() => ChatService.AppendMessageAsync(UserMessage(session.Id)));
                }
            }
        );

        await GrantPermissionAsync(OmniAgentPermissions.AgentHostAccess, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    (await ChatService.GetChatableAgentsAsync()).ShouldHaveSingleItem();
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));
                }
            }
        );
    }

    [Fact]
    public async Task Filtering_On_A_Hidden_Property_Should_Leave_Shared_Agents_Out()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    var result = await AgentService.GetGridPagedListAsync(
                        new AgentGridPagedResultRequestDto
                        {
                            Filters =
                            [
                                new GridPagedResultRequestDto.GridFilterDescriptor
                                {
                                    Property = nameof(AgentListDto.UserEmail),
                                    FilterOperator = GridPagedResultRequestDto.GridFilterOperator.StartsWith,
                                    FilterValue = scenario.Owner.Email[..1]
                                }
                            ]
                        }
                    );

                    result.Total.ShouldBe(0);
                }
            }
        );
    }

    [Theory]
    [InlineData("EventPublisher")]
    [InlineData("AgentMessaging")]
    [InlineData("OmniManager")]
    public async Task Agent_That_Reaches_Other_Agents_Should_Not_Be_Usable_By_Members(string pluginName)
    {
        Scenario scenario = null!;
        ChatSessionDto session = null!;

        await WithUnitOfWorkAsync(
            async () =>
            {
                scenario = await CreateScenarioAsync();

                using (SignIn(scenario.Member))
                {
                    session = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                    await ChatService.AppendMessageAsync(UserMessage(session.Id));
                    (await ChatService.GetPendingUserMessagesAsync()).ShouldHaveSingleItem();
                }

                await InsertPluginAsync(scenario.Agent.Id, pluginName);
            }
        );

        // Host access must not lift this restriction.
        await GrantPermissionAsync(OmniAgentPermissions.AgentHostAccess, scenario.Member);

        await WithUnitOfWorkAsync(
            async () =>
            {
                using (SignIn(scenario.Member))
                {
                    await ShouldHaveNoAccessAsync(scenario);
                    await Should.ThrowAsync<UserFriendlyException>(() => ChatService.AppendMessageAsync(UserMessage(session.Id)));
                    (await ChatService.GetPendingUserMessagesAsync()).ShouldBeEmpty();
                }

                using (SignIn(scenario.Owner))
                {
                    (await ChatService.GetChatableAgentsAsync()).ShouldHaveSingleItem();
                }
            }
        );
    }

    [Fact]
    public async Task Blocked_Participant_Should_Block_The_Conversation()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                var ownAgent = await CreateAgentAsync(scenario.Member.Id, scenario.Agent.NodeId);
                ChatSessionDto session;

                using (SignIn(scenario.Member))
                {
                    session = await ChatService.CreateAsync(
                        new CreateChatSessionDto
                        {
                            AgentId = ownAgent.Id,
                            Mode = ChatSessionMode.Multi,
                            ParticipantAgentIds = [scenario.Agent.Id]
                        }
                    );
                }

                await InsertPluginAsync(scenario.Agent.Id, "EventPublisher");

                using (SignIn(scenario.Member))
                {
                    await Should.ThrowAsync<UserFriendlyException>(() => ChatService.AppendMessageAsync(UserMessage(session.Id)));
                }
            }
        );
    }

    [Fact]
    public async Task Member_Conversation_Should_Never_Act_As_The_Owner()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                var resolver = GetRequiredService<ChatCallerResolver>();
                var pendingActions = ServiceProvider.GetRequiredService<IChatPendingActionAppService>();
                ChatSessionDto ownerSession;
                ChatSessionDto memberSession;

                using (SignIn(scenario.Owner))
                {
                    ownerSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                using (SignIn(scenario.Member))
                {
                    memberSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, memberSession.Id.ToString())).ShouldBeNull();
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, Guid.NewGuid().ToString())).ShouldBeNull();
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, ownerSession.Id.ToString())).ShouldBe(scenario.Owner.Id);
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, null)).ShouldBe(scenario.Owner.Id);
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, string.Empty)).ShouldBe(scenario.Owner.Id);
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, ChatCallerSessionIds.ExternalChannel)).ShouldBeNull();
                (await resolver.ResolveUserIdAsync(scenario.Agent.Id, "telegram:12345")).ShouldBeNull();

                await Should.ThrowAsync<EntityNotFoundException>(
                    () => pendingActions.CreateAsync(scenario.Owner.Id, StopAgentAction(memberSession.Id, scenario.Agent.Id))
                );

                var ownerAction = await pendingActions.CreateAsync(
                    scenario.Owner.Id,
                    StopAgentAction(ownerSession.Id, scenario.Agent.Id)
                );

                await Should.ThrowAsync<EntityNotFoundException>(
                    () => pendingActions.ExecuteAsync(scenario.Member.Id, ownerAction.Id)
                );
            }
        );
    }

    [Fact]
    public async Task Activity_Text_Should_Only_Be_Visible_To_The_Conversation_Owner()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var scenario = await CreateScenarioAsync();
                ChatSessionDto memberSession;

                using (SignIn(scenario.Member))
                {
                    memberSession = await ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id });
                }

                var chatting = new AgentActivityDto { AgentId = scenario.Agent.Id, ChatSessionId = memberSession.Id };
                var automation = new AgentActivityDto { AgentId = scenario.Agent.Id };

                using (SignIn(scenario.Member))
                {
                    var sessionIds = (await ChatService.GetPagedListAsync(new ChatSessionListRequestDto())).Items.Select(x => x.Id).ToList();

                    AgentActivityRedaction.CanSeeText(chatting, sessionIds, isSharedAgent: true).ShouldBeTrue();
                    AgentActivityRedaction.CanSeeText(automation, sessionIds, isSharedAgent: true).ShouldBeFalse();
                }

                using (SignIn(scenario.Owner))
                {
                    var sessionIds = (await ChatService.GetPagedListAsync(new ChatSessionListRequestDto())).Items.Select(x => x.Id).ToList();

                    AgentActivityRedaction.CanSeeText(chatting, sessionIds, isSharedAgent: false).ShouldBeFalse();
                    AgentActivityRedaction.CanSeeText(automation, sessionIds, isSharedAgent: false).ShouldBeTrue();
                }
            }
        );
    }

    private static CreateChatPendingActionDto StopAgentAction(Guid sessionId, Guid agentId) => new()
    {
        ChatSessionId = sessionId,
        RequestedByAgentId = agentId,
        ActionType = ChatPendingActionTypes.StopAgent,
        Title = "Stop",
        ParametersJson = $"{{\"agentId\":\"{agentId}\"}}"
    };

    // Permission grants are cached until the unit of work that changes them completes.
    private Task GrantPermissionAsync(string permission, IdentityUser user) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IPermissionManager>().SetAsync(
                permission,
                UserPermissionValueProvider.ProviderName,
                user.Id.ToString(),
                true
            )
        );

    private Task TriggerAsync(Scenario scenario) =>
        AutomationService.TriggerManualAutomationAsync(
            new TriggerManualAutomationRequestDto { AutomationId = scenario.Automation.Id }
        );

    private async Task<Agent> CreateAgentAsync(Guid userId, Guid nodeId)
    {
        var agent = await InsertAsync(
            new Agent
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = AgentStatus.Running,
                UserId = userId,
                NodeId = nodeId,
                ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
            }
        );

        await InsertPluginAsync(agent.Id, "WebChat");

        return agent;
    }

    private async Task ShouldHaveNoAccessAsync(Scenario scenario)
    {
        var agents = await AgentService.GetGridPagedListAsync(new AgentGridPagedResultRequestDto());

        agents.Total.ShouldBe(0);
        (await AutomationService.GetPagedListAsync(new AutomationListRequestDto())).Items.ShouldBeEmpty();
        (await ChatService.GetChatableAgentsAsync()).ShouldBeEmpty();

        await Should.ThrowAsync<EntityNotFoundException>(
            () => ChatService.CreateAsync(new CreateChatSessionDto { AgentId = scenario.Agent.Id })
        );
        await Should.ThrowAsync<EntityNotFoundException>(() => TriggerAsync(scenario));
    }

    private static AutomationUpsertDto ValidAutomation(Guid id, Guid agentId) => new()
    {
        Id = id,
        Name = "Changed",
        Description = "Changed by a member.",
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
                TargetAgentId = agentId,
                Name = "Step",
                Description = "Do something.",
                ExecutionType = AutomationStepExecutionType.AIAssisted
            }
        ]
    };

    private static AppendChatSessionMessageDto UserMessage(Guid sessionId) => new()
    {
        ChatSessionId = sessionId,
        Role = ChatMessageRole.User,
        Content = "hello"
    };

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

    private Task<AgentPlugin> InsertPluginAsync(Guid agentId, string pluginName) =>
        InsertAsync(
            new AgentPlugin
            {
                AgentId = agentId,
                PluginName = pluginName,
                IsEnabled = true,
                Configuration = new AgentPluginConfigurationDictionary()
            }
        );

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

    private async Task<Scenario> CreateScenarioAsync()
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

        var agent = await CreateAgentAsync(owner.Id, node.Id);

        var automation = await InsertAsync(
            new Automation(Guid.NewGuid())
            {
                UserId = owner.Id,
                Name = "Run me",
                Description = "Manual automation.",
                Type = AutomationType.Manual,
                IsActive = true,
                Steps = [new AutomationStep { Order = 1, Name = "Run", TargetAgentId = agent.Id }]
            }
        );

        await InsertAsync(
            new ResourceShare(Guid.NewGuid())
            {
                ResourceType = ResourceType.Agent,
                ResourceId = agent.Id,
                GranteeType = GranteeType.Role,
                GranteeId = role.Id,
                Capabilities = ResourceCapability.View
            }
        );

        return new Scenario(owner, member, outsider, agent, automation, role);
    }

    private static ResourceShareListRequestDto Request(Guid agentId) =>
        new() { ResourceType = ResourceType.Agent, ResourceId = agentId };

    private sealed record Scenario(
        IdentityUser Owner,
        IdentityUser Member,
        IdentityUser Outsider,
        Agent Agent,
        Automation Automation,
        IdentityRole Role);
}