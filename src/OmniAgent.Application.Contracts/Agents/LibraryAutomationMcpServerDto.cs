namespace OmniAgent.Agents;

public class LibraryAutomationMcpServerDto
{
    public string Name { get; set; } = null!;

    public string Endpoint { get; set; } = null!;

    public AgentMcpTransportType TransportType { get; set; }

    public McpToolApprovalMode ApprovalMode { get; set; } = McpToolApprovalMode.Destructive;
}