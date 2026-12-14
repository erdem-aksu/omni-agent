using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentFunctionDto
{
    public string Name { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string? PluginName { get; set; }

    public string? PluginDisplayName { get; set; }

    public string FullyQualifiedName { get; set; } = null!;

    public string FullyQualifiedDisplayName { get; set; } = null!;

    public string? Description { get; set; }

    public List<AgentFunctionParameterDto> Parameters { get; set; } = [];

    public AgentFunctionReturnParameterDto? ReturnParameter { get; set; }
}