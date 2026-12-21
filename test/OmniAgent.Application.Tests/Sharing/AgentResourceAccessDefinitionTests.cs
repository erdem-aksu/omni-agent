using System;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Permissions;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace OmniAgent.Sharing;

public class AgentResourceAccessDefinitionTests
{
    private readonly AgentResourceAccessDefinition _definition =
        new(Substitute.For<IRepository<Agent, Guid>>());

    [Fact]
    public void Default_Should_Grant_Viewing_And_Reading_Data()
    {
        _definition.GrantingPermissions(ResourceCapability.View)
            .ShouldHaveSingleItem().ShouldBe(OmniAgentPermissions.Agents.Default);
        _definition.GrantingPermissions(ResourceCapability.ReadData)
            .ShouldHaveSingleItem().ShouldBe(OmniAgentPermissions.Agents.Default);
    }

    [Fact]
    public void Upsert_Should_Grant_Editing_Sharing_And_Running()
    {
        _definition.GrantingPermissions(ResourceCapability.Edit)
            .ShouldHaveSingleItem().ShouldBe(OmniAgentPermissions.Agents.Upsert);
        _definition.GrantingPermissions(ResourceCapability.Share)
            .ShouldHaveSingleItem().ShouldBe(OmniAgentPermissions.Agents.Upsert);
        _definition.GrantingPermissions(ResourceCapability.Run).ShouldContain(OmniAgentPermissions.Agents.Upsert);
        _definition.GrantingPermissions(ResourceCapability.Delegate).ShouldContain(OmniAgentPermissions.Agents.Upsert);
    }

    [Fact]
    public void TriggerShared_Should_Grant_Running_And_Delegating()
    {
        _definition.GrantingPermissions(ResourceCapability.Run).ShouldContain(OmniAgentPermissions.Agents.TriggerShared);
        _definition.GrantingPermissions(ResourceCapability.Delegate)
            .ShouldContain(OmniAgentPermissions.Agents.TriggerShared);
    }

    [Fact]
    public void Approve_Should_Need_The_Approve_Permission()
    {
        _definition.GrantingPermissions(ResourceCapability.Approve)
            .ShouldHaveSingleItem().ShouldBe(OmniAgentPermissions.Agents.Approve);
    }
}
