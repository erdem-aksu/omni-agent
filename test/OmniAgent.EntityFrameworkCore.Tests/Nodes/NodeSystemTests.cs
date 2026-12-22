using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using OmniAgent.Agents;
using OmniAgent.Agents.Jobs;
using OmniAgent.BackgroundJobs;
using OmniAgent.Emailing;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Security.Claims;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Volo.Abp.Validation;
using Xunit;

namespace OmniAgent.Nodes;

public class NodeSystemTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private INodeAppService NodeAppService => ServiceProvider.GetRequiredService<INodeAppService>();

    private IRepository<Node, Guid> NodeRepository => ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();

    private IRepository<Agent, Guid> AgentRepository => ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();

    private SwitchableContainerRemover ContainerRemover => (SwitchableContainerRemover)ServiceProvider.GetRequiredService<INodeContainerRemover>();

    public NodeSystemTests()
    {
        ((FakeJobManager)ServiceProvider.GetRequiredService<IHangfireJobManager>()).Reset();
        ContainerRemover.Result = true;
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<INodeContainerRemover>(new SwitchableContainerRemover()));
        services.Replace(ServiceDescriptor.Singleton<IHangfireJobManager>(new FakeJobManager()));
    }

    [Fact]
    public async Task Enroll_Should_Accept_A_Registration_Token_Only_Once()
    {
        var registration = await NodeAppService.CreateRegistrationTokenAsync();

        var result = await NodeAppService.EnrollAsync(new NodeEnrollDto { RegistrationToken = registration.Token, Name = "box" });

        (await NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = result.Token })).NodeId.ShouldBe(result.NodeId);
        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.EnrollAsync(new NodeEnrollDto { RegistrationToken = registration.Token, Name = "other" })
        );
        (await NodeRepository.GetAsync(result.NodeId)).TokenHash.ShouldNotBe(result.Token);
    }

    [Fact]
    public async Task Enroll_Should_Reject_Unknown_And_Expired_Tokens()
    {
        var token = NodeTokens.Generate();
        await ServiceProvider.GetRequiredService<IRepository<NodeRegistrationToken, Guid>>().InsertAsync(
            new NodeRegistrationToken(Guid.NewGuid())
            {
                TokenHash = NodeTokens.Hash(token),
                ExpiresAtUtc = ServiceProvider.GetRequiredService<IClock>().Now.AddMinutes(-1)
            },
            autoSave: true
        );

        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.EnrollAsync(new NodeEnrollDto { RegistrationToken = token, Name = "late" })
        );
        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.EnrollAsync(new NodeEnrollDto { RegistrationToken = NodeTokens.Generate(), Name = "guess" })
        );
    }

    [Fact]
    public async Task Disabled_Node_Token_Should_Stop_Working_Everywhere()
    {
        var node = await CreateNodeAsync();
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);
        var agent = await CreateAgentAsync(node.Id);

        await NodeAppService.SetDisabledAsync(node.Id, true);

        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = token })
        );
        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.RegisterNodeAsync(new NodeRegisterDto { Token = token })
        );
        await Should.ThrowAsync<UserFriendlyException>(() => NodeAppService.RegenerateTokenAsync(node.Id));

        using (UseAgentClient(agent.Id))
        {
            var approvals = ServiceProvider.GetRequiredService<IApprovalAppService>();

            await Should.ThrowAsync<UserFriendlyException>(
                () => approvals.CreateForClientAsync(
                    new ApprovalCreateDto
                    {
                        Token = token,
                        ExternalId = Guid.NewGuid().ToString("N"),
                        AgentId = agent.Id,
                        Action = "run",
                        ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(1)
                    }
                )
            );
            await Should.ThrowAsync<UserFriendlyException>(
                () => approvals.GetDecisionForClientAsync(
                    new ApprovalDecisionDto { Token = token, ExternalId = Guid.NewGuid().ToString("N") }
                )
            );
        }

        await NodeAppService.SetDisabledAsync(node.Id, false);

        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = token })
        );
    }

    [Fact]
    public async Task Agent_Token_Should_Work_Only_For_Its_Own_Agent_And_Node()
    {
        var node = await CreateNodeAsync();
        var otherNode = await CreateNodeAsync();
        var nodeToken = await NodeAppService.RegenerateTokenAsync(node.Id);
        await NodeAppService.RegenerateTokenAsync(otherNode.Id);
        var agent = await CreateAgentAsync(node.Id);
        var otherNodeAgent = await CreateAgentAsync(otherNode.Id);
        var agentToken = NodeTokens.DeriveAgentToken(nodeToken, agent.Id);

        (await NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = agentToken })).NodeId.ShouldBe(node.Id);

        var forgedForOtherNode = NodeTokens.DeriveAgentToken(nodeToken, otherNodeAgent.Id);
        var forgedSignature = agentToken[..^1] + (agentToken[^1] == 'A' ? 'B' : 'A');

        foreach (var token in new[] { forgedForOtherNode, forgedSignature, $"{Guid.NewGuid():N}.{agentToken[33..]}" })
        {
            await Should.ThrowAsync<UserFriendlyException>(
                () => NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = token })
            );
        }

        await NodeAppService.RegenerateTokenAsync(node.Id);

        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = agentToken })
        );

        await NodeAppService.SetDisabledAsync(node.Id, true);

        await Should.ThrowAsync<UserFriendlyException>(
            () => NodeAppService.HeartbeatAsync(new NodeHeartbeatDto { Token = agentToken })
        );
    }

    [Fact]
    public async Task Register_Should_Replace_Capabilities_And_Keep_Admin_Tags()
    {
        var node = await CreateNodeAsync(x => x.Tags = ["gpu"]);
        var token = await NodeAppService.RegenerateTokenAsync(node.Id);

        await NodeAppService.RegisterNodeAsync(new NodeRegisterDto { Token = token, Capabilities = ["Git", "process"] });
        await NodeAppService.RegisterNodeAsync(new NodeRegisterDto { Token = token, Capabilities = ["git"] });

        var reloaded = await NodeRepository.GetAsync(node.Id);

        reloaded.Capabilities.ShouldBe("[\"git\"]");
        reloaded.Tags.ShouldBe(new[] { "gpu" });
    }

    [Fact]
    public async Task Placement_Should_Deny_Disabled_Offline_And_Untagged_Nodes()
    {
        var tag = $"t-{Guid.NewGuid():N}";
        var disabled = await CreateNodeAsync(x =>
        {
            x.Tags = [tag];
            x.IsDisabled = true;
        });
        var offline = await CreateNodeAsync(x =>
        {
            x.Tags = [tag];
            x.OfflineSinceUtc = DateTime.UtcNow;
        });
        var untagged = await CreateNodeAsync();

        foreach (var nodeId in new[] { disabled.Id, offline.Id, untagged.Id, Guid.Empty })
        {
            await WithUnitOfWorkAsync(
                async () => await Should.ThrowAsync<UserFriendlyException>(() => UpsertAgentAsync(nodeId, tag))
            );
        }
    }

    [Fact]
    public async Task Placement_Should_Choose_The_Node_With_The_Required_Tag()
    {
        var tag = $"t-{Guid.NewGuid():N}";
        await CreateNodeAsync();
        var tagged = await CreateNodeAsync(x => x.Tags = [tag]);
        var userId = await CreateUserAsync();

        using (UseUser(userId))
        {
            AgentDto? created = null;

            await WithUnitOfWorkAsync(async () => created = await UpsertAgentAsync(Guid.Empty, tag));

            created!.NodeId.ShouldBe(tagged.Id);
            created.RequiredTags.ShouldBe(new[] { tag });
        }
    }

    [Fact]
    public async Task Editing_A_Disabled_Node_Should_Keep_It_Disabled_And_List_Its_Tags()
    {
        var node = await CreateNodeAsync(x =>
        {
            x.IsDisabled = true;
            x.IsEnrolled = true;
        });

        await WithUnitOfWorkAsync(
            async () => await NodeAppService.UpsertAsync(
                new NodeUpsertDto
                {
                    Id = node.Id,
                    Name = node.Name,
                    Kind = NodeKind.Docker,
                    Host = "npipe://./pipe/docker_engine",
                    ApiEndpoint = "http://host.docker.internal:44313",
                    Tags = [" GPU ", "gpu"],
                    ConcurrencyStamp = node.ConcurrencyStamp
                }
            )
        );

        var list = await NodeAppService.GetPagedListAsync(new NodeListRequestDto { Search = node.Name });
        var item = list.Items.Single(x => x.Id == node.Id);

        item.Tags.ShouldBe(new[] { "gpu" });
        item.IsDisabled.ShouldBeTrue();
        item.IsEnrolled.ShouldBeTrue();
        item.Kind.ShouldBe(NodeKind.LocalWorker);
    }

    [Theory]
    [InlineData(NodeKind.Docker, AgentStatus.Creating)]
    [InlineData(NodeKind.LocalWorker, AgentStatus.Restarting)]
    public async Task Moving_An_Agent_With_A_Container_Should_Clear_It_And_Rebuild_On_The_New_Node(NodeKind targetKind, AgentStatus expected)
    {
        var source = await CreateNodeAsync();
        var target = await CreateNodeAsync(x => x.Kind = targetKind);
        var agent = await CreateAgentAsync(source.Id);

        AgentDto result = null!;

        using (UseUser(agent.UserId))
        {
            await WithUnitOfWorkAsync(async () => result = await MoveAgentAsync(agent, target.Id));
        }

        result.NodeKind.ShouldBe(targetKind);

        var moved = await AgentRepository.GetAsync(agent.Id);

        moved.NodeId.ShouldBe(target.Id);
        moved.ContainerId.ShouldBeNull();
        moved.ClientTokenHash.ShouldBeNull();
        moved.Status.ShouldBe(expected);

        (await NodeRepository.GetAsync(source.Id)).ConcurrencyStamp.ShouldBe(source.ConcurrencyStamp);
        (await NodeRepository.GetAsync(target.Id)).ConcurrencyStamp.ShouldBe(target.ConcurrencyStamp);
    }

    [Fact]
    public async Task Agent_Should_Stay_On_Its_Docker_Node_When_The_Container_Cannot_Be_Removed()
    {
        var source = await CreateNodeAsync(x => x.Kind = NodeKind.Docker);
        var target = await CreateNodeAsync();
        var agent = await CreateAgentAsync(source.Id);

        ContainerRemover.Result = false;

        using (UseUser(agent.UserId))
        {
            await Should.ThrowAsync<UserFriendlyException>(
                () => WithUnitOfWorkAsync(async () => await MoveAgentAsync(agent, target.Id))
            );
        }

        var unchanged = await AgentRepository.GetAsync(agent.Id);

        unchanged.ContainerId.ShouldBe("container");
        unchanged.ClientTokenHash.ShouldBe(agent.ClientTokenHash);
    }

    [Fact]
    public async Task Supervisor_Should_Requeue_An_Agent_Stuck_Creating_Only_Once_Per_Window()
    {
        var node = await CreateNodeAsync(x => x.Kind = NodeKind.Docker);
        var stuck = await CreateAgentAsync(node.Id, status: AgentStatus.Creating, lastModified: DateTime.UtcNow.AddHours(-1));
        var fresh = await CreateAgentAsync(node.Id, status: AgentStatus.Creating, lastModified: DateTime.UtcNow);
        var jobs = (FakeJobManager)ServiceProvider.GetRequiredService<IHangfireJobManager>();
        var supervisor = ServiceProvider.GetRequiredService<IAgentSupervisorJob>();

        await supervisor.ExecuteAsync();
        await supervisor.ExecuteAsync();

        jobs.Jobs.Count(x => x == typeof(IAgentCreateJob)).ShouldBe(1);
        (await AgentRepository.GetAsync(stuck.Id)).LastModificationTime!.Value.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-1));
        (await AgentRepository.GetAsync(fresh.Id)).Status.ShouldBe(AgentStatus.Creating);
    }

    [Fact]
    public async Task Supervisor_Should_Persist_Failed_Attempts_And_Fail_The_Agent_Past_The_Threshold()
    {
        var node = await CreateNodeAsync(x => x.Kind = NodeKind.Docker);
        var agent = await CreateAgentAsync(node.Id);
        var supervisor = ServiceProvider.GetRequiredService<IAgentSupervisorJob>();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await supervisor.ExecuteAsync();

            var retried = await AgentRepository.GetAsync(agent.Id);

            retried.FailedAttempts.ShouldBe(attempt);
            retried.Status.ShouldBe(AgentStatus.Running);
        }

        await supervisor.ExecuteAsync();

        var failed = await AgentRepository.GetAsync(agent.Id);

        failed.Status.ShouldBe(AgentStatus.Error);
        failed.FailedAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task Supervisor_Should_Reset_Failed_Attempts_Of_A_Stopped_Local_Agent()
    {
        var node = await CreateNodeAsync();
        var agent = await CreateAgentAsync(node.Id, status: AgentStatus.Stopped);

        agent.ContainerId = null;
        agent.FailedAttempts = 2;
        await AgentRepository.UpdateAsync(agent, autoSave: true);

        await ServiceProvider.GetRequiredService<IAgentSupervisorJob>().ExecuteAsync();

        (await AgentRepository.GetAsync(agent.Id)).FailedAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task Supervisor_Should_Not_Count_A_Started_Local_Worker_As_A_Failed_Attempt()
    {
        var node = await CreateNodeAsync();
        var agent = await CreateAgentAsync(node.Id);

        agent.ContainerId = null;
        await AgentRepository.UpdateAsync(agent, autoSave: true);

        var configuration = ServiceProvider.GetRequiredService<IConfiguration>();
        configuration["LocalAgentLauncher:Enabled"] = "true";
        configuration["LocalAgentLauncher:ExecutablePath"] = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");

        await ServiceProvider.GetRequiredService<IAgentSupervisorJob>().ExecuteAsync();

        (await AgentRepository.GetAsync(agent.Id)).FailedAttempts.ShouldBe(0);
    }

    [Fact]
    public async Task Create_And_Update_Jobs_Should_Fail_For_An_Unknown_Agent_And_Skip_Agents_That_Need_Nothing()
    {
        var node = await CreateNodeAsync(x => x.Kind = NodeKind.Docker);
        var running = await CreateAgentAsync(node.Id);
        var creating = await CreateAgentAsync(node.Id, status: AgentStatus.Creating);
        var deleted = await CreateAgentAsync(node.Id, status: AgentStatus.Creating);
        var createJob = ServiceProvider.GetRequiredService<IAgentCreateJob>();
        var updateJob = ServiceProvider.GetRequiredService<IAgentUpdateJob>();

        await AgentRepository.DeleteAsync(deleted, autoSave: true);

        await Should.ThrowAsync<EntityNotFoundException>(() => createJob.ExecuteAsync(new AgentCreateJobArgs(Guid.NewGuid())));
        await Should.ThrowAsync<EntityNotFoundException>(() => updateJob.ExecuteAsync(new AgentUpdateJobArgs(Guid.NewGuid())));

        await createJob.ExecuteAsync(new AgentCreateJobArgs(running.Id));
        await createJob.ExecuteAsync(new AgentCreateJobArgs(deleted.Id));
        await updateJob.ExecuteAsync(new AgentUpdateJobArgs(creating.Id) { NewStatus = AgentStatus.Running });
        await updateJob.ExecuteAsync(new AgentUpdateJobArgs(deleted.Id) { NewStatus = AgentStatus.Running });

        (await AgentRepository.GetAsync(running.Id)).Status.ShouldBe(AgentStatus.Running);
        (await AgentRepository.GetAsync(creating.Id)).Status.ShouldBe(AgentStatus.Creating);
    }

    [Theory]
    [InlineData(AgentStatus.Running)]
    [InlineData(AgentStatus.Restarting)]
    public async Task Update_Job_Should_Recreate_A_Docker_Agent_That_Has_No_Container(AgentStatus newStatus)
    {
        var node = await CreateNodeAsync(x => x.Kind = NodeKind.Docker);
        var agent = await CreateAgentAsync(node.Id, status: AgentStatus.Error);
        var jobs = (FakeJobManager)ServiceProvider.GetRequiredService<IHangfireJobManager>();

        agent.ContainerId = null;
        await AgentRepository.UpdateAsync(agent, autoSave: true);

        await ServiceProvider.GetRequiredService<IAgentUpdateJob>()
            .ExecuteAsync(new AgentUpdateJobArgs(agent.Id) { NewStatus = newStatus });

        (await AgentRepository.GetAsync(agent.Id)).Status.ShouldBe(AgentStatus.Creating);
        jobs.Jobs.ShouldBe([typeof(IAgentCreateJob)]);
    }

    [Fact]
    public async Task Moving_An_Agent_That_Is_Creating_Should_Be_Refused()
    {
        var source = await CreateNodeAsync();
        var target = await CreateNodeAsync();
        var agent = await CreateAgentAsync(source.Id, status: AgentStatus.Creating);

        using (UseUser(agent.UserId))
        {
            var exception = await Should.ThrowAsync<UserFriendlyException>(
                () => WithUnitOfWorkAsync(async () => await MoveAgentAsync(agent, target.Id))
            );

            exception.Message.ShouldContain("being created");
        }

        (await AgentRepository.GetAsync(agent.Id)).ContainerId.ShouldBe("container");
    }

    [Fact]
    public async Task Docker_Node_Should_Not_Be_Saved_Without_An_Api_Address()
    {
        await Should.ThrowAsync<AbpValidationException>(
            () => NodeAppService.UpsertAsync(CreateDockerDto())
        );
    }

    [Fact]
    public async Task Registry_Password_Should_Be_Stored_Encrypted_Hidden_And_Kept_When_Left_Empty()
    {
        var encryption = ServiceProvider.GetRequiredService<IStringEncryptionService>();
        var dto = CreateDockerDto();
        dto.ApiEndpoint = "http://host.docker.internal:44313";
        dto.RegistryPassword = "secret";

        var created = await NodeAppService.UpsertAsync(dto);
        var stored = await NodeRepository.GetAsync(created.Id);

        stored.RegistryPassword.ShouldNotBeNullOrEmpty();
        stored.RegistryPassword.ShouldNotBe("secret");
        encryption.Decrypt(stored.RegistryPassword).ShouldBe("secret");
        ServiceProvider.GetRequiredService<IObjectMapper>().Map<Node, NodeUpsertDto>(stored).RegistryPassword.ShouldBeNull();

        dto.Id = created.Id;
        dto.ConcurrencyStamp = created.ConcurrencyStamp;
        dto.RegistryPassword = null;

        var updated = await NodeAppService.UpsertAsync(dto);

        (await NodeRepository.GetAsync(created.Id)).RegistryPassword.ShouldBe(stored.RegistryPassword);

        dto.ConcurrencyStamp = updated.ConcurrencyStamp;
        dto.RegistryPassword = "other";
        await NodeAppService.UpsertAsync(dto);

        encryption.Decrypt((await NodeRepository.GetAsync(created.Id)).RegistryPassword).ShouldBe("other");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Reassign_Should_Not_Move_Without_Opt_In_And_Confirmed_Removal(bool optIn, bool removed)
    {
        var tag = $"t-{Guid.NewGuid():N}";
        var (source, target) = await CreateDockerPairAsync(tag, optIn);
        var agent = await CreateAgentAsync(source.Id, tag);
        var remover = new FakeContainerRemover(removed && optIn);
        var jobs = new FakeJobManager();

        await ReassignAsync([source, target], remover, jobs);

        var reloaded = await AgentRepository.GetAsync(agent.Id);

        reloaded.NodeId.ShouldBe(source.Id);
        reloaded.ContainerId.ShouldBe("container");
        jobs.Enqueued.ShouldBe(0);
    }

    [Fact]
    public async Task Reassign_Should_Not_Move_An_Agent_That_Is_Creating()
    {
        var tag = $"t-{Guid.NewGuid():N}";
        var (source, target) = await CreateDockerPairAsync(tag, optIn: true);
        var agent = await CreateAgentAsync(source.Id, tag, AgentStatus.Creating);
        var jobs = new FakeJobManager();

        await ReassignAsync([source, target], new FakeContainerRemover(true), jobs);

        (await AgentRepository.GetAsync(agent.Id)).NodeId.ShouldBe(source.Id);
        jobs.Enqueued.ShouldBe(0);
    }

    [Fact]
    public async Task Reassign_Should_Move_Only_After_The_Old_Container_Is_Gone()
    {
        var tag = $"t-{Guid.NewGuid():N}";
        var (source, target) = await CreateDockerPairAsync(tag, optIn: true);
        var agent = await CreateAgentAsync(source.Id, tag);
        var jobs = new FakeJobManager();

        await ReassignAsync([source, target], new FakeContainerRemover(true), jobs);

        var reloaded = await AgentRepository.GetAsync(agent.Id);

        reloaded.NodeId.ShouldBe(target.Id);
        reloaded.ContainerId.ShouldBeNull();
        reloaded.ClientTokenHash.ShouldBeNull();
        reloaded.Status.ShouldBe(AgentStatus.Creating);
        jobs.Enqueued.ShouldBe(1);
    }

    [Fact]
    public async Task Offline_Monitor_Should_Ignore_Idle_Nodes_And_Alert_Once()
    {
        var stale = ServiceProvider.GetRequiredService<IClock>().Now.AddHours(-1);
        var idle = new Node(Guid.NewGuid()) { Name = "idle", LastHeartbeatAtUtc = stale };
        var busy = new Node(Guid.NewGuid()) { Name = "busy", LastHeartbeatAtUtc = stale };
        var agent = new Agent { NodeId = busy.Id, Status = AgentStatus.Running, LastModificationTime = stale };
        var emailer = new FakeEmailer();
        var monitor = new NodeOfflineMonitor(emailer, ServiceProvider.GetRequiredService<IClock>(), NullLogger<NodeOfflineMonitor>.Instance);

        await monitor.MarkOfflineAsync([idle, busy], [agent]);
        await monitor.MarkOfflineAsync([idle, busy], [agent]);

        idle.OfflineSinceUtc.ShouldBeNull();
        busy.OfflineSinceUtc.ShouldNotBeNull();
        emailer.OfflineAlerts.ShouldBe(1);
    }

    [Fact]
    public async Task Status_Should_Count_Agents_By_Status_And_Skip_Container_State_On_Local_Workers()
    {
        var node = await CreateNodeAsync(x =>
        {
            x.LastHeartbeatAtUtc = ServiceProvider.GetRequiredService<IClock>().Now;
            x.Capabilities = "[\"git\"]";
        });
        var other = await CreateNodeAsync();

        await CreateAgentAsync(node.Id);
        await CreateAgentAsync(node.Id);
        await CreateAgentAsync(other.Id);

        var stopped = await CreateAgentAsync(node.Id);

        stopped.Status = AgentStatus.Stopped;
        await AgentRepository.UpdateAsync(stopped, autoSave: true);

        var status = await NodeAppService.GetStatusAsync(node.Id, new NodeStatusRequestDto());

        status.IsOnline.ShouldBeTrue();
        status.Capabilities.ShouldBe(new[] { "git" });
        status.AgentCount.ShouldBe(3);
        status.TotalCount.ShouldBe(3);
        status.RunningCount.ShouldBe(2);
        status.StoppedCount.ShouldBe(1);
        status.ErrorCount.ShouldBe(0);
        status.Agents.Count.ShouldBe(3);
        status.Agents.ShouldAllBe(x => x.ContainerState == null);
    }

    [Fact]
    public async Task Status_Should_Report_Unknown_Container_State_When_Docker_Is_Unreachable()
    {
        var node = await CreateNodeAsync(x =>
        {
            x.Kind = NodeKind.Docker;
            x.Host = "http://docker.invalid:2375";
        });

        await CreateAgentAsync(node.Id);

        var status = await NodeAppService.GetStatusAsync(node.Id, new NodeStatusRequestDto());

        status.IsOnline.ShouldBeFalse();
        status.Agents.Single().ContainerState.ShouldBe("unknown");
    }

    [Fact]
    public async Task Status_Should_Page_And_Filter_Agents_While_Counts_Cover_The_Whole_Node()
    {
        var node = await CreateNodeAsync();

        for (var i = 0; i < 5; i++)
        {
            await CreateAgentAsync(node.Id);
        }

        var failed = await CreateAgentAsync(node.Id);

        failed.Status = AgentStatus.Error;
        await AgentRepository.UpdateAsync(failed, autoSave: true);

        var page = await NodeAppService.GetStatusAsync(
            node.Id,
            new NodeStatusRequestDto { PageIndex = 1, PageSize = 4 }
        );

        page.Agents.Count.ShouldBe(2);
        page.TotalCount.ShouldBe(6);
        page.AgentCount.ShouldBe(6);
        page.RunningCount.ShouldBe(5);
        page.ErrorCount.ShouldBe(1);

        var errors = await NodeAppService.GetStatusAsync(
            node.Id,
            new NodeStatusRequestDto { Status = AgentStatus.Error }
        );

        errors.Agents.Single().Id.ShouldBe(failed.Id);
        errors.TotalCount.ShouldBe(1);
        errors.RunningCount.ShouldBe(5);

        var searched = await NodeAppService.GetStatusAsync(
            node.Id,
            new NodeStatusRequestDto { Search = failed.Name.ToUpperInvariant() }
        );

        searched.Agents.Single().Id.ShouldBe(failed.Id);
    }

    private Task ReassignAsync(List<Node> nodes, INodeContainerRemover remover, IHangfireJobManager jobs) =>
        WithUnitOfWorkAsync(
            async () => await new NodeAgentReassigner(
                AgentRepository,
                remover,
                jobs,
                ServiceProvider.GetRequiredService<IUnitOfWorkManager>(),
                NullLogger<NodeAgentReassigner>.Instance
            ).ReassignAsync(nodes)
        );

    private async Task<(Node Source, Node Target)> CreateDockerPairAsync(string tag, bool optIn)
    {
        var source = await CreateNodeAsync(x =>
        {
            x.Kind = NodeKind.Docker;
            x.Tags = [tag];
            x.IsDisabled = true;
            x.ReassignAgents = optIn;
        });
        var target = await CreateNodeAsync(x =>
        {
            x.Kind = NodeKind.Docker;
            x.Tags = [tag];
            x.TokenHash = NodeTokens.Hash(NodeTokens.Generate());
        });

        return (source, target);
    }

    private static NodeUpsertDto CreateDockerDto() =>
        new()
        {
            Name = $"node-{Guid.NewGuid():N}",
            Kind = NodeKind.Docker,
            Host = "npipe://./pipe/docker_engine"
        };

    private Task<Node> CreateNodeAsync(Action<Node>? configure = null)
    {
        var node = new Node(Guid.NewGuid()) { Name = $"node-{Guid.NewGuid():N}", Kind = NodeKind.LocalWorker };
        configure?.Invoke(node);

        return NodeRepository.InsertAsync(node, autoSave: true);
    }

    private async Task<Guid> CreateUserAsync()
    {
        var id = Guid.NewGuid();

        await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>()
            .InsertAsync(new IdentityUser(id, $"user-{id:N}", $"{id:N}@test.local"), autoSave: true);

        return id;
    }

    private async Task<Agent> CreateAgentAsync(
        Guid nodeId,
        string? requiredTag = null,
        AgentStatus status = AgentStatus.Running,
        DateTime? lastModified = null) =>
        await AgentRepository.InsertAsync(
            new Agent(Guid.NewGuid())
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = status,
                LastModificationTime = lastModified,
                UserId = await CreateUserAsync(),
                NodeId = nodeId,
                ContainerId = "container",
                ClientTokenHash = "hash",
                RequiredTags = requiredTag == null ? [] : [requiredTag],
                ModelConfig = new AgentModelConfig { Type = AgentModelProviderIds.OpenAI, Model = "gpt-test" }
            },
            autoSave: true
        );

    private Task<AgentDto> UpsertAgentAsync(Guid nodeId, string requiredTag) =>
        ServiceProvider.GetRequiredService<IAgentAppService>().UpsertAsync(
            new AgentUpsertDto
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                NodeId = nodeId,
                RequiredTags = [requiredTag],
                ModelConfig = new AgentModelConfigUpsertDto
                {
                    Type = AgentModelProviderIds.OpenAI,
                    Model = "gpt-test",
                    ApiKey = "key"
                }
            }
        );

    private Task<AgentDto> MoveAgentAsync(Agent agent, Guid nodeId) =>
        ServiceProvider.GetRequiredService<IAgentAppService>().UpsertAsync(
            new AgentUpsertDto
            {
                Id = agent.Id,
                Name = agent.Name,
                Version = agent.Version,
                NodeId = nodeId,
                Status = agent.Status,
                ConcurrencyStamp = agent.ConcurrencyStamp,
                ModelConfig = new AgentModelConfigUpsertDto
                {
                    Type = AgentModelProviderIds.OpenAI,
                    Model = "gpt-test",
                    ApiKey = "key",
                    ConcurrencyStamp = agent.ModelConfig.ConcurrencyStamp
                }
            }
        );

    private IDisposable UseAgentClient(Guid agentId) =>
        UsePrincipal(
            new Claim(AbpClaimTypes.ClientId, AgentClientConsts.ClientId),
            new Claim(AgentClientConsts.ClaimType, agentId.ToString())
        );

    private IDisposable UseUser(Guid userId) => UsePrincipal(new Claim(AbpClaimTypes.UserId, userId.ToString()));

    private IDisposable UsePrincipal(params Claim[] claims) =>
        ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));

    private sealed class FakeContainerRemover(bool result) : INodeContainerRemover
    {
        public Task<bool> TryRemoveAsync(Node node, Guid agentId) => Task.FromResult(result);
    }

    private sealed class SwitchableContainerRemover : INodeContainerRemover
    {
        public bool Result { get; set; } = true;

        public Task<bool> TryRemoveAsync(Node node, Guid agentId) => Task.FromResult(Result);
    }

    private sealed class FakeEmailer : IWorkflowEmailer
    {
        public int OfflineAlerts { get; private set; }

        public Task SendPasswordResetAsync(IdentityUser user, string url) => Task.CompletedTask;

        public Task SendEmailConfirmationAsync(IdentityUser user, string url) => Task.CompletedTask;

        public Task SendNodeOfflineAsync(string nodeName, DateTime lastHeartbeatAtUtc)
        {
            OfflineAlerts++;

            return Task.CompletedTask;
        }

        public Task SendAutomationPausedAsync(Guid userId, string automationName, int failureCount) => Task.CompletedTask;
    }
}