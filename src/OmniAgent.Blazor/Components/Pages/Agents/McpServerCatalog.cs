using System.Collections.Generic;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public sealed record McpServerCatalogItem(
    string Title,
    string Name,
    AgentMcpTransportType TransportType,
    string Endpoint,
    string DescriptionKey,
    string? HeaderName = null);

public static class McpServerCatalog
{
    public static IReadOnlyList<McpServerCatalogItem> Items { get; } =
    [
        new("Filesystem", "Filesystem", AgentMcpTransportType.Stdio, "npx -y @modelcontextprotocol/server-filesystem C:\\allowed-folder", "McpCatalog:Filesystem"),
        new("Memory", "Memory", AgentMcpTransportType.Stdio, "npx -y @modelcontextprotocol/server-memory", "McpCatalog:Memory"),
        new("Sequential Thinking", "SequentialThinking", AgentMcpTransportType.Stdio, "npx -y @modelcontextprotocol/server-sequential-thinking", "McpCatalog:SequentialThinking"),
        new("Playwright", "Playwright", AgentMcpTransportType.Stdio, "npx -y @playwright/mcp@latest", "McpCatalog:Playwright"),
        new("Fetch", "Fetch", AgentMcpTransportType.Stdio, "uvx mcp-server-fetch", "McpCatalog:Fetch"),
        new("GitHub", "GitHub", AgentMcpTransportType.Http, "https://api.githubcopilot.com/mcp/", "McpCatalog:GitHub", "Authorization"),
        new("Microsoft Learn", "MicrosoftLearn", AgentMcpTransportType.Http, "https://learn.microsoft.com/api/mcp", "McpCatalog:MicrosoftLearn"),
        new("DeepWiki", "DeepWiki", AgentMcpTransportType.Http, "https://mcp.deepwiki.com/mcp", "McpCatalog:DeepWiki")
    ];
}