using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp.ObjectMapping;
using Xunit;

namespace OmniAgent.Files;

public class ObjectMapperBootTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    [Fact]
    public void Should_Map_Agent_Via_ABP_ObjectMapper_Without_Leaking_Secrets()
    {
        var objectMapper = ServiceProvider.GetRequiredService<IObjectMapper>();
        var agent = new Agent
        {
            Name = "boot-agent",
            Node = new Node(),
            ModelConfig = new AgentModelConfig { ApiKey = "secret-key" },
            Plugins = new List<AgentPlugin>()
        };

        var dto = objectMapper.Map<Agent, AgentDto>(agent);

        dto.Name.ShouldBe("boot-agent");
        dto.ModelConfig.ApiKey.ShouldBeNull();
    }

    [Fact]
    public void Should_Project_Via_AppObjectMapper()
    {
        var appObjectMapper = ServiceProvider.GetRequiredService<IAppObjectMapper>();
        var queryable = new List<Agent>
        {
            new()
            {
                Name = "boot-agent",
                User = new Volo.Abp.Identity.IdentityUser(System.Guid.NewGuid(), "boot-user", "boot@test.com"),
                Node = new OmniAgent.Nodes.Node { Name = "boot-server" },
                ModelConfig = new AgentModelConfig { Type = "OpenAI", Model = "boot-model" },
                Plugins = new List<AgentPlugin> { new(), new() },
                Automations = new List<Automation> { new() }
            }
        }.AsQueryable();

        var dto = appObjectMapper.ProjectTo<Agent, AgentListDto>(queryable).First();

        dto.Name.ShouldBe("boot-agent");
        dto.ModelConfigModel.ShouldBe("boot-model");
        dto.ModelConfigType.ShouldBe("OpenAI");
        dto.PluginsCount.ShouldBe(2);
        dto.AutomationsCount.ShouldBe(1);
        dto.McpServersCount.ShouldBe(0);
    }

    [Fact]
    public void Should_Discover_Local_Host_Plugins()
    {
        var pluginManager = ServiceProvider.GetRequiredService<AgentPluginManager>();

        pluginManager.GetPluginDefinition("FileSystem")!.PluginType.ShouldBe(typeof(IAgentFileSystemPlugin));
        pluginManager.GetPluginDefinition("Process")!.PluginType.ShouldBe(typeof(IAgentProcessPlugin));
        pluginManager.GetPluginDefinition("Git")!.PluginType.ShouldBe(typeof(IAgentGitPlugin));
    }
}