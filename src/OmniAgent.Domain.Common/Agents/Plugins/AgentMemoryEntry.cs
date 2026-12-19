using System;

namespace OmniAgent.Agents.Plugins;

public sealed record AgentMemoryEntry(string Key, string Value, DateTime? UpdatedAtUtc);