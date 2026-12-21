using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentPresenceCacheItem
{
    public Dictionary<string, DateTimeOffset> Connections { get; set; } = [];
}