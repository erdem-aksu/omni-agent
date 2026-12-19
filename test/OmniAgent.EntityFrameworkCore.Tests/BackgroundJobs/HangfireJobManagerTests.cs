using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Uow;
using Xunit;

namespace OmniAgent.BackgroundJobs;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class HangfireJobManagerTests : OmniAgentEntityFrameworkCoreTestBase
{
    private IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetRequiredService<IUnitOfWorkManager>();

    [Fact]
    public async Task Enqueue_Should_Wait_For_The_Unit_Of_Work_To_Complete()
    {
        var manager = new HangfireJobManager(UnitOfWorkManager);

        using (UnitOfWorkManager.Begin(requiresNew: true))
        {
            await manager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(Guid.NewGuid()));
        }

        using var unitOfWork = UnitOfWorkManager.Begin(requiresNew: true);

        await manager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(Guid.NewGuid()));

        await Should.ThrowAsync<InvalidOperationException>(() => unitOfWork.CompleteAsync());
    }

    [Fact]
    public async Task Enqueue_Should_Run_Immediately_Without_A_Unit_Of_Work()
    {
        var manager = new HangfireJobManager(UnitOfWorkManager);

        await Should.ThrowAsync<InvalidOperationException>(
            () => manager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(Guid.NewGuid()))
        );
    }
}