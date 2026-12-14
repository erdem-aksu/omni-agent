using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AgentMcpTransportType
{
    [Display(Description = $"Enum:{nameof(AgentMcpTransportType)}.{nameof(Http)}")]
    Http = 0,

    [Display(Description = $"Enum:{nameof(AgentMcpTransportType)}.{nameof(Stdio)}")]
    Stdio = 1
}