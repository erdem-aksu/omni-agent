namespace OmniAgent.Agents;

public class ManagedModelProviderSummaryDto
{
    public string Id { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public AgentModelModality Modalities { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsDbDefined { get; set; }

    public bool SupportsFunctionCalling { get; set; }

    public bool SupportsStreaming { get; set; }
}