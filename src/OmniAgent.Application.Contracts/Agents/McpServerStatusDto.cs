using System;

namespace OmniAgent.Agents;

public class McpServerStatusDto
{
    public Guid McpServerId { get; set; }

    public string Endpoint { get; set; } = null!;

    public AgentMcpTransportType TransportType { get; set; }

    public bool Success { get; set; }

    public McpServerTestError? Error { get; set; }

    public int? StatusCode { get; set; }

    public int ToolCount { get; set; }

    public DateTime CheckedAt { get; set; }
}