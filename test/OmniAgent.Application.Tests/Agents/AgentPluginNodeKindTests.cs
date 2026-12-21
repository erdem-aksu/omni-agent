using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.Nodes;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentPluginNodeKindTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private AgentPluginManager PluginManager => ServiceProvider.GetRequiredService<AgentPluginManager>();

    [Fact]
    public void Plugins_Without_A_Restriction_Should_Support_Every_Node_Kind()
    {
        var definition = new AgentPluginDefinition();

        foreach (var nodeKind in Enum.GetValues<NodeKind>())
        {
            definition.SupportsNodeKind(nodeKind).ShouldBeTrue();
        }
    }

    [Fact]
    public void File_System_Plugin_Should_Only_Support_Local_Process_Node_Kinds()
    {
        var definition = PluginManager.GetPluginDefinition("FileSystem")!;

        definition.SupportsNodeKind(NodeKind.LocalWorker).ShouldBeTrue();
        definition.SupportsNodeKind(NodeKind.Docker).ShouldBeFalse();
    }

    [Fact]
    public void Unrestricted_Plugin_Should_Support_Docker()
    {
        PluginManager.GetPluginDefinition("Telegram")!.SupportsNodeKind(NodeKind.Docker).ShouldBeTrue();
    }

    [Theory]
    [InlineData(NodeKind.Docker, false)]
    [InlineData(NodeKind.LocalWorker, true)]
    public async Task Kernel_Should_Skip_Plugins_Unsupported_On_The_Node_Kind(NodeKind nodeKind, bool loaded)
    {
        var builder = ServiceProvider.GetRequiredService<AgentKernelBuilder>();
        var kernel = Kernel.CreateBuilder().Build();

        await builder.LoadAgentPluginsAsync(
            kernel,
            new AgentDto
            {
                Id = Guid.NewGuid(),
                NodeKind = nodeKind,
                Plugins =
                [
                    new AgentPluginDto
                    {
                        PluginName = "FileSystem",
                        IsEnabled = true,
                        Configuration = new AgentPluginConfigurationDictionary
                        {
                            ["AllowedRoots"] = new List<string> { "/tmp" }
                        }
                    }
                ]
            }
        );

        kernel.Plugins.Any(x => x.Name == "FileSystem").ShouldBe(loaded);
    }
}