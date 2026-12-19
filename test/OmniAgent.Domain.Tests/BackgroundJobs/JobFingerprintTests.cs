using System;
using System.Reflection;
using Hangfire.Common;
using OmniAgent.Agents.Jobs;
using Shouldly;
using Xunit;

namespace OmniAgent.BackgroundJobs;

public class JobFingerprintTests
{
    [Fact]
    public void Shared_Resource_Should_Give_Create_Update_And_Delete_Jobs_Of_One_Agent_The_Same_Key()
    {
        var id = Guid.NewGuid();
        var create = GetSharedFingerprint<IAgentCreateJob>(new AgentCreateJobArgs(id));

        GetSharedFingerprint<IAgentUpdateJob>(new AgentUpdateJobArgs(id)).ShouldBe(create);
        GetSharedFingerprint<IAgentDeleteJob>(new AgentDeleteJobArgs(id)).ShouldBe(create);
        GetSharedFingerprint<IAgentCreateJob>(new AgentCreateJobArgs(Guid.NewGuid())).ShouldNotBe(create);
    }

    [Fact]
    public void Resource_Should_Stay_Specific_To_The_Job_Unless_It_Is_Shared()
    {
        var id = Guid.NewGuid();
        var create = CreateJob<IAgentCreateJob>(new AgentCreateJobArgs(id));
        var update = CreateJob<IAgentUpdateJob>(new AgentUpdateJobArgs(id));

        JobFingerprint.Get(create, AgentJobArgsBase.LockResource)
            .ShouldNotBe(JobFingerprint.Get(update, AgentJobArgsBase.LockResource));
        JobFingerprint.Get(create, AgentJobArgsBase.LockResource)
            .ShouldNotBe(JobFingerprint.Get(create, AgentJobArgsBase.LockResource, isSharedResource: true));
    }

    [Theory]
    [InlineData(typeof(IAgentCreateJob))]
    [InlineData(typeof(IAgentUpdateJob))]
    [InlineData(typeof(IAgentDeleteJob))]
    public void Agent_Jobs_Should_Lock_On_The_Shared_Agent_Resource(Type jobType)
    {
        var attribute = jobType.GetCustomAttribute<DisableConcurrentExecutionByStateWithRetryAttribute>()!;

        attribute.IsSharedResource.ShouldBeTrue();
    }

    [Fact]
    public void Supervisor_Should_Not_Run_Concurrently()
    {
        typeof(IAgentSupervisorJob).GetCustomAttribute<DisableConcurrentExecutionByStateAttribute>().ShouldNotBeNull();
    }

    private static string GetSharedFingerprint<TJob>(object args) =>
        JobFingerprint.Get(CreateJob<TJob>(args), AgentJobArgsBase.LockResource, isSharedResource: true);

    private static Job CreateJob<TJob>(object args) =>
        Job.FromExpression(
            BackgroundJobArgsHelper.CreateJobMethodExpression<TJob>(
                args,
                BackgroundJobArgsHelper.GetJobArgsType(typeof(TJob))
            )
        );
}