using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace OmniAgent.Agents;

public class AgentHostAccessCheckerTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private AgentHostAccessChecker Checker => ServiceProvider.GetRequiredService<AgentHostAccessChecker>();

    private AgentPluginDefinition GetDefinition(string name) =>
        ServiceProvider.GetRequiredService<AgentPluginManager>().GetPluginDefinition(name)!;

    private static AgentMcpServer CreateMcpServer(AgentMcpTransportType transportType, string endpoint) =>
        new(Guid.NewGuid())
        {
            Name = "mcp",
            Endpoint = endpoint,
            TransportType = transportType,
            IsActive = true
        };

    private static AgentMcpServerUpsertDto ToInput(AgentMcpServer server, string? endpoint = null, AgentMcpTransportType? transportType = null) =>
        new()
        {
            Id = server.Id,
            Name = server.Name,
            Endpoint = endpoint ?? server.Endpoint,
            TransportType = transportType ?? server.TransportType,
            IsActive = server.IsActive
        };

    [Fact]
    public void Host_Access_Plugins_Should_Be_Exactly_The_Local_Execution_Plugins()
    {
        var names = ServiceProvider.GetRequiredService<AgentPluginManager>()
            .GetAllPluginDefinitions()
            .Where(x => x.RequiresHostAccess)
            .Select(x => x.Name)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        names.ShouldBe(new[] { "Browser", "ExternalAgent", "FileSystem", "Git", "Process" });
    }

    [Fact]
    public void New_Stdio_Mcp_Server_Should_Be_Rejected()
    {
        Should.Throw<UserFriendlyException>(
            () => Checker.EnsureMcpServersAllowed(
                [new AgentMcpServerUpsertDto { Name = "mcp", Endpoint = "npx some-server", TransportType = AgentMcpTransportType.Stdio }],
                []
            )
        );
    }

    [Fact]
    public void Unchanged_Existing_Stdio_Mcp_Server_Should_Be_Allowed()
    {
        var existing = CreateMcpServer(AgentMcpTransportType.Stdio, "npx some-server");
        var input = ToInput(existing);
        input.IsActive = false;
        input.Name = "renamed";

        Checker.EnsureMcpServersAllowed([input], [existing]);
    }

    [Fact]
    public void Changed_Stdio_Endpoint_Should_Be_Rejected()
    {
        var existing = CreateMcpServer(AgentMcpTransportType.Stdio, "npx some-server");

        Should.Throw<UserFriendlyException>(
            () => Checker.EnsureMcpServersAllowed([ToInput(existing, endpoint: "powershell -c calc")], [existing])
        );
    }

    [Fact]
    public void Switching_Http_Mcp_Server_To_Stdio_Should_Be_Rejected()
    {
        var existing = CreateMcpServer(AgentMcpTransportType.Http, "https://mcp.example.test");

        Should.Throw<UserFriendlyException>(
            () => Checker.EnsureMcpServersAllowed([ToInput(existing, transportType: AgentMcpTransportType.Stdio)], [existing])
        );
    }

    [Fact]
    public void Http_Mcp_Server_Should_Be_Allowed()
    {
        Checker.EnsureMcpServersAllowed(
            [new AgentMcpServerUpsertDto { Name = "mcp", Endpoint = "https://mcp.example.test", TransportType = AgentMcpTransportType.Http }],
            []
        );
    }

    [Fact]
    public void Regular_Plugin_Should_Not_Be_Restricted()
    {
        Checker.ApplyRestrictedPlugin(
                GetDefinition("Telegram"),
                new AgentPluginUpsertDto { PluginName = "Telegram", IsEnabled = true },
                null
            )
            .ShouldBeFalse();
    }

    [Fact]
    public void Enabling_New_Host_Access_Plugin_Should_Be_Rejected()
    {
        Should.Throw<UserFriendlyException>(
            () => Checker.ApplyRestrictedPlugin(
                GetDefinition("Process"),
                new AgentPluginUpsertDto { PluginName = "Process", IsEnabled = true },
                null
            )
        );

        Should.Throw<UserFriendlyException>(
            () => Checker.ApplyRestrictedPlugin(
                GetDefinition("Process"),
                new AgentPluginUpsertDto { PluginName = "Process", IsEnabled = true },
                new AgentPlugin(Guid.NewGuid()) { PluginName = "Process", IsEnabled = false }
            )
        );
    }

    [Fact]
    public void Existing_Host_Access_Plugin_Should_Keep_Configuration_And_Allow_Disabling()
    {
        var existing = new AgentPlugin(Guid.NewGuid())
        {
            PluginName = "Process",
            IsEnabled = true,
            Configuration = new AgentPluginConfigurationDictionary { ["AllowedCommands"] = new List<string> { "git" } }
        };

        var handled = Checker.ApplyRestrictedPlugin(
            GetDefinition("Process"),
            new AgentPluginUpsertDto
            {
                PluginName = "Process",
                IsEnabled = true,
                Configuration = new AgentPluginConfigurationDictionary { ["AllowedCommands"] = new List<string> { "powershell" } }
            },
            existing
        );

        handled.ShouldBeTrue();
        existing.IsEnabled.ShouldBeTrue();
        existing.Configuration.GetValueOrDefaultAs<List<string>>("AllowedCommands").ShouldBe(new[] { "git" });

        Checker.ApplyRestrictedPlugin(
                GetDefinition("Process"),
                new AgentPluginUpsertDto { PluginName = "Process", IsEnabled = false },
                existing
            )
            .ShouldBeTrue();

        existing.IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void Disabled_Host_Access_Plugin_Entry_Should_Be_Ignored()
    {
        Checker.ApplyRestrictedPlugin(
                GetDefinition("Process"),
                new AgentPluginUpsertDto { PluginName = "Process", IsEnabled = false },
                null
            )
            .ShouldBeTrue();
    }

    [Fact]
    public void Template_With_Host_Access_Should_Be_Rejected()
    {
        Should.Throw<UserFriendlyException>(
            () => Checker.EnsureTemplateAllowed(
                new LibraryAutomation { Plugins = [new LibraryAutomationPlugin { PluginName = "ExternalAgent" }] }
            )
        );

        Should.Throw<UserFriendlyException>(
            () => Checker.EnsureTemplateAllowed(
                new LibraryAutomation
                {
                    McpServers = [new LibraryAutomationMcpServer { Name = "mcp", Endpoint = "npx x", TransportType = AgentMcpTransportType.Stdio }]
                }
            )
        );

        Checker.EnsureTemplateAllowed(
            new LibraryAutomation
            {
                Plugins = [new LibraryAutomationPlugin { PluginName = "Telegram" }],
                McpServers = [new LibraryAutomationMcpServer { Name = "mcp", Endpoint = "https://mcp.example.test", TransportType = AgentMcpTransportType.Http }]
            }
        );
    }

    [Fact]
    public void Introduces_Host_Access_Should_Detect_New_Items_Only()
    {
        var stdio = CreateMcpServer(AgentMcpTransportType.Stdio, "npx some-server");
        var entity = new Agent
        {
            Plugins = [new AgentPlugin(Guid.NewGuid()) { PluginName = "Process", IsEnabled = true }],
            McpServers = [stdio]
        };

        Checker.IntroducesHostAccess(
                new AgentUpsertDto
                {
                    Plugins = [new AgentPluginUpsertDto { PluginName = "Process", IsEnabled = true }],
                    McpServers = [ToInput(stdio)]
                },
                entity
            )
            .ShouldBeFalse();

        Checker.IntroducesHostAccess(
                new AgentUpsertDto { Plugins = [new AgentPluginUpsertDto { PluginName = "Git", IsEnabled = true }] },
                entity
            )
            .ShouldBeTrue();

        Checker.IntroducesHostAccess(
                new AgentUpsertDto { McpServers = [ToInput(stdio, endpoint: "npx other-server")] },
                entity
            )
            .ShouldBeTrue();
    }
}