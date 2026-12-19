using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentMemorySaveForClientDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public Guid AgentId { get; set; }

    public string Key { get; set; } = null!;

    public string Value { get; set; } = null!;
}