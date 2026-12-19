using System.Collections.Generic;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public sealed record McpServerCatalogItem(
    string Title,
    string Name,
    AgentMcpTransportType TransportType,
    string Endpoint,
    string DescriptionKey,
    string? HeaderName = null,
    McpToolApprovalMode? ApprovalMode = null);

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
        new("DeepWiki", "DeepWiki", AgentMcpTransportType.Http, "https://mcp.deepwiki.com/mcp", "McpCatalog:DeepWiki"),
        new("Notion", "Notion", AgentMcpTransportType.Http, "https://mcp.notion.com/mcp", "McpCatalog:Notion", "Authorization"),
        new("Linear", "Linear", AgentMcpTransportType.Http, "https://mcp.linear.app/mcp", "McpCatalog:Linear", "Authorization"),
        new("Atlassian (Jira & Confluence)", "Atlassian", AgentMcpTransportType.Http, "https://mcp.atlassian.com/v1/mcp", "McpCatalog:Atlassian", "Authorization"),
        new("Google Drive", "GoogleDrive", AgentMcpTransportType.Http, "https://drivemcp.googleapis.com/mcp/v1", "McpCatalog:GoogleDrive", "Authorization"),
        new("Google Calendar", "GoogleCalendar", AgentMcpTransportType.Http, "https://calendarmcp.googleapis.com/mcp/v1", "McpCatalog:GoogleCalendar", "Authorization"),
        new("PostgreSQL (read-only)", "Postgres", AgentMcpTransportType.Stdio, "uvx postgres-mcp --access-mode=restricted postgresql://user:password@localhost:5432/dbname", "McpCatalog:Postgres", ApprovalMode: McpToolApprovalMode.Always),
        new("Home Assistant", "HomeAssistant", AgentMcpTransportType.Http, "http://homeassistant.local:8123/api/mcp", "McpCatalog:HomeAssistant", "Authorization", McpToolApprovalMode.Destructive),
        new("SSH", "Ssh", AgentMcpTransportType.Stdio, "npx -y @aiondadotcom/mcp-ssh", "McpCatalog:Ssh", ApprovalMode: McpToolApprovalMode.Always)
    ];
}