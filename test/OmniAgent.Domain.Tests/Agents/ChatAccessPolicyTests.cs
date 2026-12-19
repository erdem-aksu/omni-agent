using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class ChatAccessPolicyTests
{
    [Fact]
    public void Empty_Allowlists_Should_Deny_Everything()
    {
        ChatAccessPolicy.IsAllowed(false, true, "chat", [], "user", []).ShouldBeFalse();
        ChatAccessPolicy.IsAllowed(true, true, "user", [], "user", []).ShouldBeFalse();
    }

    [Fact]
    public void Group_Should_Be_Allowed_When_Listed_And_Users_Are_Unrestricted()
    {
        ChatAccessPolicy.IsAllowed(false, false, "chat", ["chat"], "anyone", []).ShouldBeTrue();
        ChatAccessPolicy.IsAllowed(false, false, "other", ["chat"], "anyone", []).ShouldBeFalse();
    }

    [Fact]
    public void Group_Users_Should_Be_Restricted_When_Users_Are_Listed()
    {
        ChatAccessPolicy.IsAllowed(false, false, "chat", ["chat"], "alice", ["alice"]).ShouldBeTrue();
        ChatAccessPolicy.IsAllowed(false, false, "chat", ["chat"], "mallory", ["alice"]).ShouldBeFalse();
    }

    [Fact]
    public void Direct_Messages_Should_Need_The_Flag_And_A_Listed_User()
    {
        ChatAccessPolicy.IsAllowed(true, true, "alice", [], "alice", ["alice"]).ShouldBeTrue();
        ChatAccessPolicy.IsAllowed(true, false, "alice", [], "alice", ["alice"]).ShouldBeFalse();
        ChatAccessPolicy.IsAllowed(true, true, "mallory", [], "mallory", ["alice"]).ShouldBeFalse();
    }
}