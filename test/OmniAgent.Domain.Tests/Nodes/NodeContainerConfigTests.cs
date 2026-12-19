using System;
using System.Collections.Generic;
using Shouldly;
using Xunit;

namespace OmniAgent.Nodes;

public class NodeContainerConfigTests
{
    public static IEnumerable<object[]> ContainerChanges =>
    [
        [new Action<Node>(x => x.ApiEndpoint = "http://other:1")],
        [new Action<Node>(x => x.WebEndpoint = "http://other:2")],
        [new Action<Node>(x => x.DockerNetwork = "other")],
        [new Action<Node>(x => x.ContainerImage = "registry/other")],
        [new Action<Node>(x => x.Token = "other-token")]
    ];

    public static IEnumerable<object[]> UnrelatedChanges =>
    [
        [new Action<Node>(x => x.Name = "other")],
        [new Action<Node>(x => x.MaxAgents = 9)],
        [new Action<Node>(x => x.RegistryUsername = "user")],
        [new Action<Node>(x => x.RegistryPassword = "secret")],
        [new Action<Node>(x => x.RegistryServerAddress = "registry")]
    ];

    [Theory]
    [MemberData(nameof(ContainerChanges))]
    public void Fingerprint_Should_Change_When_The_Container_Settings_Change(Action<Node> change)
    {
        var node = CreateNode();
        var before = NodeContainerConfig.GetFingerprint(node);

        change(node);

        NodeContainerConfig.GetFingerprint(node).ShouldNotBe(before);
    }

    [Theory]
    [MemberData(nameof(UnrelatedChanges))]
    public void Fingerprint_Should_Ignore_Settings_The_Container_Does_Not_Use(Action<Node> change)
    {
        var node = CreateNode();
        var before = NodeContainerConfig.GetFingerprint(node);

        change(node);

        NodeContainerConfig.GetFingerprint(node).ShouldBe(before);
    }

    [Fact]
    public void Empty_Image_Should_Be_The_Same_As_The_Default_Image()
    {
        var node = CreateNode();
        node.ContainerImage = "omni-agent";
        var explicitImage = NodeContainerConfig.GetFingerprint(node);

        node.ContainerImage = " ";

        NodeContainerConfig.GetImage(node).ShouldBe("omni-agent");
        NodeContainerConfig.GetFingerprint(node).ShouldBe(explicitImage);
    }

    [Fact]
    public void Container_Should_Only_Be_Current_When_Its_Label_Matches_The_Node()
    {
        var node = CreateNode();
        var labels = new Dictionary<string, string> { { NodeContainerConfig.LabelName, NodeContainerConfig.GetFingerprint(node) } };

        NodeContainerConfig.IsCurrent(node, labels).ShouldBeTrue();
        NodeContainerConfig.IsCurrent(node, null).ShouldBeFalse();
        NodeContainerConfig.IsCurrent(node, new Dictionary<string, string>()).ShouldBeFalse();

        node.ApiEndpoint = "http://other:1";

        NodeContainerConfig.IsCurrent(node, labels).ShouldBeFalse();
    }

    private static Node CreateNode() =>
        new(Guid.NewGuid())
        {
            Name = "node",
            ApiEndpoint = "http://host.docker.internal:44316",
            WebEndpoint = "http://host.docker.internal:44315",
            DockerNetwork = "net",
            ContainerImage = "omni-agent",
            Token = "token"
        };
}