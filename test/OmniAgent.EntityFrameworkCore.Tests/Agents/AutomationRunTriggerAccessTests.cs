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
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AutomationRunTriggerAccessTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private PermissionGrant? _grant;

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private IAutomationRunAppService RunService => ServiceProvider.GetRequiredService<IAutomationRunAppService>();

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    private IRepository<AutomationRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        var grant = _grant = new PermissionGrant();
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationService>(provider => new PermissionAuthorizationService(provider, grant)));
    }

    [Fact]
    public async Task Rerun_Should_Requeue_The_Owners_Automation_With_The_Stored_Trigger()
    {
        _grant!.Upsert = false;
        _grant.TriggerShared = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(CurrentUserId);
                var run = await CreateRunAsync(automation);
                var reruns = new List<AutomationRerunEventData>();

                using (Subscribe<AutomationRerunEventData>(reruns.Add))
                {
                    await AutomationService.RerunAsync(run.Id);
                }

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Pending);
                var rerun = reruns.ShouldHaveSingleItem();
                rerun.AgentId.ShouldBe(automation.AgentId);
                rerun.AutomationId.ShouldBe(automation.Id);
                rerun.TriggerEventName.ShouldBe(run.TriggerEventName);
                rerun.EventData.ShouldBe(run.TriggerEventData);
                rerun.Parameters.ShouldBe(run.TriggerParameters);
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
                var run = await CreateRunAsync(automation);
                run.TriggerEventData = new Dictionary<string, string?>
                {
                    ["message"] = "hello",
                    ["card"] = "card [REDACTED:card]"
                };
                run.TriggerParameters = new Dictionary<string, string?> { ["Name"] = "[REDACTED:secret]" };
                await Runs.UpdateAsync(run, autoSave: true);
                var reruns = new List<AutomationRerunEventData>();

                using (Subscribe<AutomationRerunEventData>(reruns.Add))
                {
                    await AutomationService.RerunAsync(run.Id);
                }

                var rerun = reruns.ShouldHaveSingleItem();
                rerun.EventData.ShouldBe(new Dictionary<string, string?> { ["message"] = "hello" });
                rerun.Parameters.ShouldBeEmpty();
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
                var run = await CreateRunAsync(automation);
                var reruns = new List<AutomationRerunEventData>();

                using (Subscribe<AutomationRerunEventData>(reruns.Add))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => AutomationService.RerunAsync(run.Id));
                }

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Completed);
                reruns.ShouldBeEmpty();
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
                var run = await CreateRunAsync(automation);

                await AutomationService.RerunAsync(run.Id);

                (await Automations.GetAsync(automation.Id)).Status.ShouldBe(AutomationStatus.Pending);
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
    public async Task Cancel_Should_Reject_A_Run_Of_Another_Users_Automation()
    {
        _grant!.Upsert = false;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync(Guid.NewGuid());
                var run = await CreateRunAsync(automation, AutomationRunStatus.Running);
                var cancels = new List<AutomationRunCancelEventData>();

                using (Subscribe<AutomationRunCancelEventData>(cancels.Add))
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => RunService.CancelAsync(run.Id));
                }

                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Running);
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
                var run = await CreateRunAsync(automation, AutomationRunStatus.Running);
                var cancels = new List<AutomationRunCancelEventData>();

                using (Subscribe<AutomationRunCancelEventData>(cancels.Add))
                {
                    await RunService.CancelAsync(run.Id);
                }

                (await Runs.GetAsync(run.Id)).Status.ShouldBe(AutomationRunStatus.Cancelled);
                var cancel = cancels.ShouldHaveSingleItem();
                cancel.AgentId.ShouldBe(automation.AgentId);
                cancel.RunId.ShouldBe(run.Id);
            }
        );
    }

    private IDisposable Subscribe<TEvent>(Action<TEvent> capture) where TEvent : class =>
        ServiceProvider.GetRequiredService<ILocalEventBus>()
            .Subscribe<TEvent>(
                eventData =>
                {
                    capture(eventData);

                    return Task.CompletedTask;
                }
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
            AgentId = agent.Id,
            Name = $"automation-{Guid.NewGuid():N}",
            Description = "Runs",
            Type = type,
            IsActive = true,
            Status = AutomationStatus.Completed
        };

        await Automations.InsertAsync(automation, autoSave: true);

        return (agent, automation);
    }

    private Task<AutomationRun> CreateRunAsync(Automation automation, AutomationRunStatus status = AutomationRunStatus.Completed) =>
        Runs.InsertAsync(
            new AutomationRun(Guid.NewGuid())
            {
                AgentId = automation.AgentId,
                AutomationId = automation.Id,
                AutomationName = automation.Name,
                TriggerType = automation.Type,
                TriggerEventName = "WebhookReceived",
                TriggerEventData = new Dictionary<string, string?> { ["message"] = "hello", ["user"] = "Ada" },
                TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" },
                StartTime = DateTime.UtcNow.AddMinutes(-1),
                Status = status
            },
            autoSave: true
        );

    private sealed class PermissionGrant
    {
        public bool Upsert { get; set; }

        public bool TriggerShared { get; set; }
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