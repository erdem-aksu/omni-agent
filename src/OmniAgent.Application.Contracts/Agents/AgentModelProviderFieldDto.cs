using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentModelProviderFieldDto
{
    public string Name { get; set; } = string.Empty;

    public AgentModelModality Modality { get; set; }

    public string Type { get; set; } = "string";

    public string? Label { get; set; }

    public string? LabelKey { get; set; }

    public List<string>? Options { get; set; }

    public double? Min { get; set; }

    public double? Max { get; set; }

    public int? MaxLength { get; set; }
}
