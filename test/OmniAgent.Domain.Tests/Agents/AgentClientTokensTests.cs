using System.Linq;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentClientTokensTests
{
    [Fact]
    public void Issue_Should_Store_Hash_Of_Returned_Token()
    {
        var agent = new Agent();

        var token = AgentClientTokens.Issue(agent);

        token.ShouldNotBeNullOrWhiteSpace();
        agent.ClientTokenHash.ShouldBe(AgentClientTokens.Hash(token));
        agent.ClientTokenHash!.Length.ShouldBe(64);
        agent.ClientTokenHash.All(x => char.IsDigit(x) || x is >= 'a' and <= 'f').ShouldBeTrue();
    }

    [Fact]
    public void Issue_Should_Rotate_Token()
    {
        var agent = new Agent();

        var first = AgentClientTokens.Issue(agent);
        var firstHash = agent.ClientTokenHash;
        var second = AgentClientTokens.Issue(agent);

        second.ShouldNotBe(first);
        agent.ClientTokenHash.ShouldNotBe(firstHash);
    }

    [Fact]
    public void Hash_Should_Ignore_Surrounding_Whitespace()
    {
        AgentClientTokens.Hash(" token ").ShouldBe(AgentClientTokens.Hash("token"));
    }
}