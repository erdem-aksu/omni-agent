using System.Collections.Generic;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AgentFunctionParameterDto
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Type { get; set; }

    public string? SimplifiedType { get; set; }

    public List<NameValueDto>? EnumValues { get; set; }

    public bool IsEnumerableType { get; set; }

    public bool IsRequired { get; set; }
}