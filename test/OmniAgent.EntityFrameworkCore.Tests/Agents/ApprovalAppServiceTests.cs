using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmniAgent.Agents.Approvals;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

public class ApprovalAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private static readonly ApprovalPermissionGrant SharedGrant = new();

    private readonly ApprovalPermissionGrant? _grant = SharedGrant;

    private IApprovalAppService ApprovalService => ServiceProvider.GetRequiredService<IApprovalAppService>();

    public ApprovalAppServiceTests() => SharedGrant.Approve = false;

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationService>(provider => new PermissionAuthorizationService(provider, SharedGrant)));
        services.Replace(ServiceDescriptor.Singleton<IPermissionChecker>(new TestPermissionChecker(SharedGrant)));
    }

    [Fact]
    public async Task GetPendingGridPagedList_Should_Page_Pending_Requests_With_Names()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();

                var older = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-2), now.AddMinutes(5));
                var newer = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-1), now.AddMinutes(5));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-3), now.AddMinutes(-1));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Approved, now.AddMinutes(-4), now.AddMinutes(5));

                var filter = new GridPagedResultRequestDto
                {
                    Top = 1,
                    Filters =
                    [
                        new GridPagedResultRequestDto.GridFilterDescriptor
                        {
                            Property = nameof(ApprovalRequestDto.AgentName),
                            FilterOperator = GridPagedResultRequestDto.GridFilterOperator.Equals,
                            FilterValue = agent.Name
                        }
                    ]
                };

                var first = await ApprovalService.GetPendingGridPagedListAsync(filter);

                first.Total.ShouldBe(2);
                var item = first.Data.ShouldHaveSingleItem();
                item.Id.ShouldBe(older.Id);
                item.AgentName.ShouldBe(agent.Name);
                item.NodeName.ShouldBe(node.Name);

                filter.Skip = 1;

                (await ApprovalService.GetPendingGridPagedListAsync(filter)).Data.ShouldHaveSingleItem().Id.ShouldBe(newer.Id);
            }
        );
    }

    [Fact]
    public async Task GetPendingByChatSession_Should_Return_Only_That_Sessions_Requests()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                var session = await ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>().InsertAsync(
                    new ChatSession(Guid.NewGuid()) { UserId = CurrentUserId, AgentId = agent.Id, Mode = ChatSessionMode.Direct },
                    autoSave: true
                );

                var inChat = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), session.Id);
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Rejected, now, now.AddMinutes(5), session.Id);

                (await ApprovalService.GetPendingByChatSessionAsync(session.Id)).ShouldHaveSingleItem().Id.ShouldBe(inChat.Id);
            }
        );
    }

    [Fact]
    public async Task Decide_Should_Close_The_Request_Once()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<UserFriendlyException>(
                () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = false })
            )
        );

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Approved)
        );
    }

    [Fact]
    public async Task Decide_Should_Require_An_Answer_When_The_Request_Asks_For_One()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), answerRequired: true)).Id;
            }
        );

        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<UserFriendlyException>(
                () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true })
            )
        );

        await WithUnitOfWorkAsync(
            () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true, Answer = "the answer" })
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);
                request.Status.ShouldBe(ApprovalRequestStatus.Approved);
                request.Answer.ShouldBe("the answer");
            }
        );
    }

    [Fact]
    public async Task Rejecting_Should_Not_Require_An_Answer()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), answerRequired: true)).Id;
            }
        );

        await WithUnitOfWorkAsync(
            () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = false })
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);
                request.Status.ShouldBe(ApprovalRequestStatus.Rejected);
                request.Answer.ShouldBeNull();
            }
        );
    }

    [Fact]
    public async Task Decide_Should_Record_The_Decider_And_The_Utc_Decision_Time()
    {
        var requestId = Guid.Empty;
        var agentId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                agentId = agent.Id;
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        var before = ServiceProvider.GetRequiredService<IClock>().Now;

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        var after = ServiceProvider.GetRequiredService<IClock>().Now;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);

                request.Status.ShouldBe(ApprovalRequestStatus.Approved);
                request.DecidedById.ShouldBe(CurrentUserId);
                request.DecidedAtUtc.ShouldNotBeNull();
                var decidedAt = request.DecidedAtUtc.Value;
                decidedAt.Kind.ShouldBe(DateTimeKind.Utc);
                decidedAt.ShouldBeGreaterThanOrEqualTo(before);
                decidedAt.ShouldBeLessThanOrEqualTo(after);

                var log = (await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>()
                        .GetListAsync(x => x.AgentId == agentId))
                    .ShouldHaveSingleItem();
                log.Message.ShouldBe($"{AgentLogAuditPrefix.Value} admin approved: Delete 'file'");
            }
        );
    }

    [Fact]
    public async Task Shared_Approver_Should_Decide_With_The_Approve_Capability()
    {
        _grant!.Approve = false;
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                var role = await ServiceProvider.GetRequiredService<IRepository<IdentityRole, Guid>>()
                    .InsertAsync(new IdentityRole(Guid.NewGuid(), $"team-{Guid.NewGuid():N}"), autoSave: true);
                var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();
                var user = new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local");
                user.AddRole(role.Id);
                await userRepository.InsertAsync(user, autoSave: true);
                await ServiceProvider.GetRequiredService<IRepository<ResourceShare, Guid>>().InsertAsync(
                    new ResourceShare(Guid.NewGuid())
                    {
                        ResourceType = ResourceType.Agent,
                        ResourceId = agent.Id,
                        GranteeType = GranteeType.Role,
                        GranteeId = role.Id,
                        Capabilities = ResourceCapability.Approve
                    },
                    autoSave: true
                );
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Approved)
        );
    }

    [Fact]
    public async Task Approver_Should_Decide_When_Only_AgentApprover()
    {
        _grant!.Approve = false;
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                await InsertApproverAsync(agent.Id, CurrentUserId.ToString());
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Approved)
        );
    }

    [Fact]
    public async Task Non_Approver_Should_Not_Decide_Another_Users_Request()
    {
        _grant!.Approve = false;
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<UserFriendlyException>(
                () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true })
            )
        );

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Pending)
        );
    }

    [Fact]
    public async Task Approve_Permission_Should_Decide_Another_Users_Request()
    {
        _grant!.Approve = true;
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Approved)
        );
    }

    [Fact]
    public async Task Pending_List_Should_Include_Requests_Of_Agents_Approved_By_The_User()
    {
        _grant!.Approve = false;
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                await InsertApproverAsync(agent.Id, CurrentUserId.ToString());
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(
            async () => (await ApprovalService.GetPendingGridPagedListAsync(new GridPagedResultRequestDto()))
                .Data.ShouldHaveSingleItem().Id.ShouldBe(requestId)
        );
    }

    [Fact]
    public async Task Automation_Owner_Should_See_And_Decide_The_Approval_Without_Agent_Access()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                requestId = (await InsertRequestAsync(
                    agent.Id,
                    node.Id,
                    ApprovalRequestStatus.Pending,
                    now,
                    now.AddMinutes(5),
                    ownerUserId: CurrentUserId
                )).Id;
            }
        );

        var pending = await WithUnitOfWorkAsync(
            () => ApprovalService.GetPendingGridPagedListAsync(new GridPagedResultRequestDto())
        );

        pending.Data.ShouldContain(x => x.Id == requestId);

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);

                request.Status.ShouldBe(ApprovalRequestStatus.Approved);
                request.DecidedById.ShouldBe(CurrentUserId);
            }
        );
    }

    [Fact]
    public async Task Another_Automations_Owner_Should_Not_See_Or_Decide_The_Approval()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync(Guid.NewGuid());
                requestId = (await InsertRequestAsync(
                    agent.Id,
                    node.Id,
                    ApprovalRequestStatus.Pending,
                    now,
                    now.AddMinutes(5),
                    ownerUserId: Guid.NewGuid()
                )).Id;
            }
        );

        var pending = await WithUnitOfWorkAsync(
            () => ApprovalService.GetPendingGridPagedListAsync(new GridPagedResultRequestDto())
        );

        pending.Data.ShouldNotContain(x => x.Id == requestId);

        await Should.ThrowAsync<UserFriendlyException>(
            () => WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }))
        );
    }

    private async Task<(Agent Agent, Node Node)> CreateAgentAsync(Guid? ownerId = null)
    {
        var userId = ownerId ?? CurrentUserId;
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == userId))
        {
            await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
        }

        var node = new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 10 };
        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent(Guid.NewGuid())
        {
            UserId = userId,
            NodeId = node.Id,
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "1.0.0",
            ModelConfig = new AgentModelConfig(Guid.NewGuid()) { Type = "test", Model = "test" }
        };
        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return (agent, node);
    }

    private Task<AgentApprover> InsertApproverAsync(Guid agentId, string userId) =>
        ServiceProvider.GetRequiredService<IRepository<AgentApprover, Guid>>().InsertAsync(
            new AgentApprover(Guid.NewGuid())
            {
                AgentId = agentId,
                Channel = TelegramApprovalChannel.ChannelName,
                UserId = userId,
                RecipientId = "42"
            },
            autoSave: true
        );

    private Task<ApprovalRequest> InsertRequestAsync(
        Guid agentId,
        Guid nodeId,
        ApprovalRequestStatus status,
        DateTime requestedAtUtc,
        DateTime expiresAtUtc,
        Guid? chatSessionId = null,
        bool answerRequired = false,
        Guid? ownerUserId = null) =>
        ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().InsertAsync(
            new ApprovalRequest
            {
                ExternalId = Guid.NewGuid().ToString("N"),
                AgentId = agentId,
                NodeId = nodeId,
                ChatSessionId = chatSessionId,
                OwnerUserId = ownerUserId,
                PluginName = "FileSystem",
                Action = "Delete 'file'",
                AnswerRequired = answerRequired,
                Status = status,
                RequestedAtUtc = requestedAtUtc,
                ExpiresAtUtc = expiresAtUtc
            },
            autoSave: true
        );

    private sealed class ApprovalPermissionGrant
    {
        public bool Approve { get; set; }
    }

    private sealed class TestPermissionChecker : IPermissionChecker
    {
        private readonly ApprovalPermissionGrant _grant;

        public TestPermissionChecker(ApprovalPermissionGrant grant)
        {
            _grant = grant;
        }

        public Task<bool> IsGrantedAsync(string name) => Task.FromResult(IsGranted(name));

        public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name) => Task.FromResult(IsGranted(name));

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names) => Task.FromResult(Check(names));

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names) =>
            Task.FromResult(Check(names));

        private MultiplePermissionGrantResult Check(string[] names)
        {
            var result = new MultiplePermissionGrantResult();

            foreach (var name in names)
            {
                result.Result[name] = IsGranted(name) ? PermissionGrantResult.Granted : PermissionGrantResult.Undefined;
            }

            return result;
        }

        private bool IsGranted(string name) =>
            name == OmniAgentPermissions.Agents.Approve && _grant.Approve;
    }

    private sealed class PermissionAuthorizationService : IAbpAuthorizationService
    {
        private readonly ApprovalPermissionGrant _grant;

        public PermissionAuthorizationService(IServiceProvider serviceProvider, ApprovalPermissionGrant grant)
        {
            ServiceProvider = serviceProvider;
            _grant = grant;
        }

        public IServiceProvider ServiceProvider { get; }

        public ClaimsPrincipal CurrentPrincipal => ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>().Principal;

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(AuthorizationResult.Success());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(
                policyName == OmniAgentPermissions.Agents.Approve && !_grant.Approve
                    ? AuthorizationResult.Failed()
                    : AuthorizationResult.Success()
            );
    }
}