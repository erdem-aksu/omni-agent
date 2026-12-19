using System;
using System.Linq;
using OmniAgent.Blazor.Hubs;
using Shouldly;
using Xunit;

namespace OmniAgent.Hubs;

public class AgentConnectionManagerTests
{
    private readonly AgentConnectionManager _manager = new();
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public void Added_Connection_Should_Be_Resolved_For_Its_Agent_And_User()
    {
        _manager.AddConnection("first", _agentId, _userId).ShouldBeNull();

        _manager.GetConnectionId(_agentId).ShouldBe("first");
        _manager.GetUserAndAgentId("first").ShouldBe((_userId, _agentId));
        _manager.GetConnectionsForUser(_userId).ShouldBe(["first"]);
    }

    [Fact]
    public void Second_Connection_Should_Replace_The_First_One()
    {
        _manager.AddConnection("first", _agentId, _userId);

        _manager.AddConnection("second", _agentId, _userId).ShouldBe("first");

        _manager.GetConnectionId(_agentId).ShouldBe("second");
        _manager.GetUserAndAgentId("first").ShouldBeNull();
        _manager.GetUserAndAgentId("second").ShouldBe((_userId, _agentId));
        _manager.GetConnectionsForUser(_userId).ShouldBe(["second"]);
    }

    [Fact]
    public void Dropping_The_Replaced_Connection_Should_Keep_The_Agent_Online()
    {
        _manager.AddConnection("first", _agentId, _userId);
        _manager.AddConnection("second", _agentId, _userId);

        _manager.RemoveConnection("first").ShouldBeFalse();

        _manager.GetConnectionId(_agentId).ShouldBe("second");
        _manager.GetConnectionsForUser(_userId).ShouldBe(["second"]);
    }

    [Fact]
    public void Dropping_The_Active_Connection_Should_Take_The_Agent_Offline()
    {
        _manager.AddConnection("first", _agentId, _userId);

        _manager.RemoveConnection("first").ShouldBeTrue();

        _manager.GetConnectionId(_agentId).ShouldBeNull();
        _manager.GetConnectionsForUser(_userId).ShouldBeEmpty();
        _manager.RemoveConnection("first").ShouldBeFalse();
    }

    [Fact]
    public void Same_Connection_Added_Twice_Should_Not_Be_Reported_As_Replaced()
    {
        _manager.AddConnection("first", _agentId, _userId);

        _manager.AddConnection("first", _agentId, _userId).ShouldBeNull();

        _manager.GetConnectionsForUser(_userId).Count().ShouldBe(1);
    }
}