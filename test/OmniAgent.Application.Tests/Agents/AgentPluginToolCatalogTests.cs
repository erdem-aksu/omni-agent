using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Localization;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentPluginToolCatalogTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private AgentPluginToolCatalog Catalog => ServiceProvider.GetRequiredService<AgentPluginToolCatalog>();

    [Theory]
    [InlineData("FileSystem", "WriteTextFile", true)]
    [InlineData("FileSystem", "Move", true)]
    [InlineData("FileSystem", "Delete", true)]
    [InlineData("FileSystem", "ReadTextFile", false)]
    [InlineData("Process", "RunProcess", true)]
    [InlineData("ExternalAgent", "RunExternalAgent", true)]
    [InlineData("Email", "SendEmail", true)]
    [InlineData("Email", "ReplyToEmail", true)]
    [InlineData("Email", "ReadEmail", false)]
    [InlineData("Email", "ListEmails", false)]
    [InlineData("Rss", "ReadFeed", false)]
    public async Task Tools_Should_Carry_Their_Default_Approval(string pluginName, string toolName, bool expected)
    {
        var tools = await Catalog.GetToolsAsync(pluginName);

        tools.Single(x => x.Name == toolName).RequiresApprovalByDefault.ShouldBe(expected);
    }

    [Fact]
    public async Task Only_Plugins_That_Need_Configuration_Should_List_No_Tools_By_Default()
    {
        var manager = ServiceProvider.GetRequiredService<AgentPluginManager>();
        var empty = new System.Collections.Generic.List<string>();

        foreach (var definition in manager.GetAllPluginDefinitions())
        {
            if ((await Catalog.GetToolsAsync(definition.Name)).Count == 0)
            {
                empty.Add(definition.Name);
            }
        }

        empty.Order().ShouldBe(["WebExtract", "WebSearch"]);
    }

    [Fact]
    public void Configuration_Should_Override_The_Default_Approval()
    {
        var configuration = new AgentPluginConfigurationDictionary();

        AgentPluginToolApproval.IsRequired(configuration, "Move", true).ShouldBeTrue();

        configuration.SetValue(
            AgentPluginToolApproval.ConfigurationKey,
            new System.Collections.Generic.Dictionary<string, bool> { ["Move"] = false }
        );

        AgentPluginToolApproval.IsRequired(configuration, "Move", true).ShouldBeFalse();
        AgentPluginToolApproval.IsRequired(configuration, "Delete", true).ShouldBeTrue();
    }

    [Fact]
    public async Task Every_Plugin_Tool_Should_Have_A_Localized_Display_Name()
    {
        var manager = ServiceProvider.GetRequiredService<AgentPluginManager>();
        var localizer = ServiceProvider.GetRequiredService<IStringLocalizerFactory>().Create<OmniAgentResource>();
        var missing = new System.Collections.Generic.List<string>();

        foreach (var definition in manager.GetAllPluginDefinitions())
        {
            foreach (var tool in await Catalog.GetToolsAsync(definition.Name))
            {
                var key = $"Plugin.{definition.Name}.{tool.Name}";

                if (localizer[key].ResourceNotFound)
                {
                    missing.Add(key);
                }
            }
        }

        missing.ShouldBeEmpty();
    }
}