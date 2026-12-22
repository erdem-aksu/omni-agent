using System;
using System.Collections.Generic;
using System.Linq;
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
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

public class AgentRunTriggerAccessTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private static readonly PermissionGrant SharedGrant = new();

    private readonly PermissionGrant? _grant = SharedGrant;

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private IAgentRunAppService RunService => ServiceProvider.GetRequiredService<IAgentRunAppService>();

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    private IRepository<AgentRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>();

    private IRepository<AutomationRun, Guid> ServerRuns => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    public AgentRunTriggerAccessTests()
    {
        SharedGrant.Upsert = false;
        SharedGrant.TriggerShared = false;
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationService>(provider => new PermissionAuthorizationService(provider, SharedGrant)));
        services.Replace(ServiceDescriptor.Singleton<IPermissionChecker>(new TestPermissionChecker(SharedGrant)));
    }

    [Fact]
    public async Task Rerun_Should_Create_A_Server_Run_For_The_Owners_Automation_With_The_Stored_Trigger()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(CurrentUserId);
                var run = await CreateServerRunAsync(automation);

                await AutomationService.RerunAsync(run.Id);

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Pending);
                var rerun = (await GetServerRunsAsync(automation.Id)).Single(x => x.Id != run.Id);
                rerun.OwnerUserId.ShouldBe(automation.UserId);
                rerun.TriggerEventName.ShouldBe(run.TriggerEventName);
                rerun.TriggerEventData.ShouldBe(run.TriggerEventData);
                rerun.TriggerParameters.ShouldBe(run.TriggerParameters);
                rerun.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(GetTargetAgentId(automation));
            }
        );
    }

    [Fact]
    public async Task Rerun_Should_Drop_Masked_Placeholders_Stored_By_Older_Runs()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(CurrentUserId);
                var run = await CreateServerRunAsync(automation);
                run.TriggerEventData = new Dictionary<string, string?>
                {
                    ["message"] = "hello",
                    ["card"] = "card [REDACTED:card]"
                };
                run.TriggerParameters = new Dictionary<string, string?> { ["Name"] = "[REDACTED:secret]" };
                await ServerRuns.UpdateAsync(run, autoSave: true);

                await AutomationService.RerunAsync(run.Id);

                var rerun = (await GetServerRunsAsync(automation.Id)).Single(x => x.Id != run.Id);
                rerun.TriggerEventData.ShouldBe(new Dictionary<string, string?> { ["message"] = "hello" });
                rerun.TriggerParameters.ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Rerun_Should_Reject_A_Run_Of_Another_Users_Automation_Without_A_Share()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateServerRunAsync(automation);

                await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.RerunAsync(run.Id));

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Completed);
                (await GetServerRunsAsync(automation.Id)).ShouldHaveSingleItem();
            }
        );
    }

    [Fact]
    public async Task Rerun_Should_Allow_An_Administrator_To_Requeue_Another_Users_Automation()
    {
        _grant!.Upsert = true;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateServerRunAsync(automation);

                await AutomationService.RerunAsync(run.Id);

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Pending);
                (await GetServerRunsAsync(automation.Id)).Count.ShouldBe(2);
            }
        );
    }

    [Fact]
    public async Task Rerun_Should_Reject_An_Unknown_Run()
    {
        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.RerunAsync(Guid.NewGuid()))
        );
    }

    [Fact]
    public async Task Rerun_Should_Reject_A_Shared_User_Without_A_Run_Share()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation), ResourceCapability.View);
                var run = await CreateRunAsync(automation);

                await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.RerunAsync(run.Id));

                (await GetServerRunsAsync(automation.Id)).ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Rerun_Should_Allow_A_Shared_User_With_TriggerShared()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = true;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation));
                var run = await CreateServerRunAsync(automation);

                await AutomationService.RerunAsync(run.Id);

                (await GetServerRunsAsync(automation.Id)).Count.ShouldBe(2);
            }
        );
    }

    [Fact]
    public async Task Resume_Should_Reject_A_Shared_User_Without_A_Run_Share()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation), ResourceCapability.View);
                var run = await CreateServerRunAsync(automation, AutomationRunStatus.Failed, CompletedServerStep());

                await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.ResumeAsync(run.Id));

                (await GetServerRunsAsync(automation.Id)).ShouldHaveSingleItem();
            }
        );
    }

    [Fact]
    public async Task Resume_Should_Reject_A_Run_Of_Another_Users_Automation_Without_A_Share()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateServerRunAsync(automation, AutomationRunStatus.Failed, CompletedServerStep());

                await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.ResumeAsync(run.Id));

                (await GetServerRunsAsync(automation.Id)).ShouldHaveSingleItem();
            }
        );
    }

    [Fact]
    public async Task TriggerShared_Should_Allow_Rerun_Without_A_Share()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = true;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateServerRunAsync(automation);

                await AutomationService.RerunAsync(run.Id);

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Pending);
                (await GetServerRunsAsync(automation.Id)).Count.ShouldBe(2);
            }
        );
    }

    [Fact]
    public async Task Resume_Should_Allow_A_Shared_User_With_TriggerShared()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = true;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation));
                var run = await CreateServerRunAsync(automation, AutomationRunStatus.Failed, CompletedServerStep());

                await AutomationService.ResumeAsync(run.Id);

                var resumed = (await GetServerRunsAsync(automation.Id)).Single(x => x.Id != run.Id);
                resumed.Steps.Single(x => x.Order == 1).Status.ShouldBe(AutomationStepStatus.Completed);
            }
        );
    }

    [Fact]
    public async Task Revoked_Share_Should_Block_Rerun_But_Not_Stop_The_Active_Run()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation));
                var run = await CreateServerRunAsync(automation, AutomationRunStatus.Running);

                await AutomationService.RerunAsync(run.Id);

                (await GetServerRunsAsync(automation.Id)).Count.ShouldBe(2);

                await ServiceProvider.GetRequiredService<IRepository<ResourceShare, Guid>>()
                    .DeleteAsync(
                        x => x.ResourceType == ResourceType.Agent && x.ResourceId == GetTargetAgentId(automation),
                        autoSave: true
                    );

                await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.RerunAsync(run.Id));

                // Revocation is checked again before a replay, but nothing cancels a run that is already executing.
                (await ServerRuns.GetAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Running);
                (await GetServerRunsAsync(automation.Id)).Count.ShouldBe(2);
            }
        );
    }

    [Fact]
    public async Task Cancel_Should_Follow_The_Run_Capability_For_A_Shared_User()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                await ShareAgentAsync(GetTargetAgentId(automation), ResourceCapability.View);
                var run = await CreateRunAsync(automation, AgentRunStatus.Running);

                await Should.ThrowAsync<EntityNotFoundException>(() => RunService.CancelAsync(run.Id));
                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Running);

                _grant.TriggerShared = true;

                await RunService.CancelAsync(run.Id);

                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Cancelled);
            }
        );
    }

    [Fact]
    public async Task Cancel_Should_Reject_A_Run_Of_Another_Users_Automation()
    {
        _grant!.Upsert = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateRunAsync(automation, AgentRunStatus.Running);
                var cancels = new List<AgentRunCancelEventData>();

                using (Subscribe<AgentRunCancelEventData>(cancels.Add))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => RunService.CancelAsync(run.Id));
                }

                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Running);
                cancels.ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Cancel_Should_Mark_The_Owners_Running_Run_And_Notify_The_Agent()
    {
        _grant!.Upsert = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(CurrentUserId);
                var run = await CreateRunAsync(automation, AgentRunStatus.Running);
                var cancels = new List<AgentRunCancelEventData>();

                using (Subscribe<AgentRunCancelEventData>(cancels.Add))
                {
                    await RunService.CancelAsync(run.Id);
                }

                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AgentRunStatus.Cancelled);
                var cancel = cancels.ShouldHaveSingleItem();
                cancel.AgentId.ShouldBe(GetTargetAgentId(automation));
                cancel.RunId.ShouldBe(run.Id);
            }
        );
    }

    private IDisposable Subscribe<TEvent>(Action<TEvent> capture) where TEvent : class =>
        ServiceProvider.GetRequiredService<IDistributedEventBus>()
            .Subscribe<TEvent>(
                eventData =>
                {
                    capture(eventData);

                    return Task.CompletedTask;
                }
            );

    private async Task<List<AutomationRun>> GetServerRunsAsync(Guid automationId) =>
        await ServerRuns.AsyncExecuter.ToListAsync(
            (await ServerRuns.WithDetailsAsync(x => x.Steps)).Where(x => x.AutomationId == automationId)
        );

    private async Task<(Agent Agent, Automation Automation)> CreateAutomationAsync(
        Guid ownerId,
        AutomationType type = AutomationType.Manual)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == ownerId))
        {
            await userRepository.InsertAsync(new IdentityUser(ownerId, $"user-{ownerId:N}", $"{ownerId:N}@test.local"), autoSave: true);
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
            UserId = ownerId,
            NodeId = node.Id
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        var automation = new Automation
        {
            UserId = ownerId,
            Name = $"automation-{Guid.NewGuid():N}",
            Description = "Runs",
            Type = type,
            IsActive = true,
            Status = AutomationStatus.Completed,
            Steps = [new AutomationStep { Order = 1, Name = "Step 1", TargetAgentId = agent.Id }]
        };

        await Automations.InsertAsync(automation, autoSave: true);

        return (agent, automation);
    }

    private Task<AutomationRun> CreateServerRunAsync(
        Automation automation,
        AutomationRunStatus status = AutomationRunStatus.Completed,
        params AutomationStepRun[] steps)
    {
        var run = new AutomationRun(Guid.NewGuid())
        {
            AutomationId = automation.Id,
            OwnerUserId = automation.UserId,
            AutomationName = automation.Name,
            TriggerType = automation.Type,
            TriggerEventName = "WebhookReceived",
            TriggerEventData = new Dictionary<string, string?> { ["message"] = "hello", ["user"] = "Ada" },
            TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" },
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            Status = status
        };

        foreach (var step in steps)
        {
            step.AutomationRunId = run.Id;
            run.Steps.Add(step);
        }

        return ServerRuns.InsertAsync(run, autoSave: true);
    }

    private Task<AgentRun> CreateRunAsync(
        Automation automation,
        AgentRunStatus status = AgentRunStatus.Completed,
        params AgentStepRun[] steps)
    {
        var run = new AgentRun(Guid.NewGuid())
        {
            AgentId = GetTargetAgentId(automation),
            AutomationId = automation.Id,
            AutomationName = automation.Name,
            TriggerType = automation.Type,
            TriggerEventName = "WebhookReceived",
            TriggerEventData = new Dictionary<string, string?> { ["message"] = "hello", ["user"] = "Ada" },
            TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" },
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            Status = status
        };

        foreach (var step in steps)
        {
            step.AgentRunId = run.Id;
            run.Steps.Add(step);
        }

        return Runs.InsertAsync(run, autoSave: true);
    }

    private static Guid GetTargetAgentId(Automation automation) =>
        automation.Steps.First(x => x.TargetAgentId.HasValue).TargetAgentId!.Value;

    private static AgentStepRun CompletedStep() =>
        new(Guid.NewGuid())
        {
            Order = 1,
            Name = "Step 1",
            Status = AgentStepStatus.Completed,
            OutputSummary = "done"
        };

    private static AutomationStepRun CompletedServerStep() =>
        new(Guid.NewGuid())
        {
            Order = 1,
            Name = "Step 1",
            Status = AutomationStepStatus.Completed,
            Result = "done",
            Step = new AutomationStep { Order = 1, Name = "Step 1" }
        };

    private async Task ShareAgentAsync(Guid agentId, ResourceCapability capabilities = ResourceCapability.View | ResourceCapability.Run)
    {
        var role = await ServiceProvider.GetRequiredService<IRepository<IdentityRole, Guid>>()
            .InsertAsync(new IdentityRole(Guid.NewGuid(), $"team-{Guid.NewGuid():N}"), autoSave: true);

        var user = new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local");
        user.AddRole(role.Id);
        await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>().InsertAsync(user, autoSave: true);

        await ServiceProvider.GetRequiredService<IRepository<ResourceShare, Guid>>()
            .InsertAsync(
                new ResourceShare(Guid.NewGuid())
                {
                    ResourceType = ResourceType.Agent,
                    ResourceId = agentId,
                    GranteeType = GranteeType.Role,
                    GranteeId = role.Id,
                    Capabilities = capabilities
                },
                autoSave: true
            );
    }

    private sealed class PermissionGrant
    {
        public bool Upsert { get; set; }

        public bool TriggerShared { get; set; }
    }

    private sealed class TestPermissionChecker : IPermissionChecker
    {
        private readonly PermissionGrant _grant;

        public TestPermissionChecker(PermissionGrant grant)
        {
            _grant = grant;
        }

        public Task<bool> IsGrantedAsync(string name) => Task.FromResult(IsGranted(name));

        public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name) => Task.FromResult(IsGranted(name));

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names) =>
            Task.FromResult(Check(names));

        public Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names) =>
            Task.FromResult(Check(names));

        private MultiplePermissionGrantResult Check(string[] names)
        {
            var result = new MultiplePermissionGrantResult();

            foreach (var name in names)
            {
                result.Result[name] = IsGranted(name)
                    ? PermissionGrantResult.Granted
                    : PermissionGrantResult.Undefined;
            }

            return result;
        }

        private bool IsGranted(string name) =>
            name switch
            {
                OmniAgentPermissions.Agents.Upsert => _grant.Upsert,
                OmniAgentPermissions.Agents.TriggerShared => _grant.TriggerShared,
                _ => false
            };
    }

    private sealed class PermissionAuthorizationService : IAbpAuthorizationService
    {
        private readonly PermissionGrant _grant;

        public PermissionAuthorizationService(IServiceProvider serviceProvider, PermissionGrant grant)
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
                policyName switch
                {
                    OmniAgentPermissions.Agents.Upsert => _grant.Upsert,
                    OmniAgentPermissions.Agents.TriggerShared => _grant.TriggerShared,
                    _ => true
                }
                    ? AuthorizationResult.Success()
                    : AuthorizationResult.Failed()
            );
    }
}