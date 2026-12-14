namespace OmniAgent.Agents.Plugins;

public interface IAgentWebSearchPlugin : IAgentPlugin
{
    string? SearchProvider { get; }

    string? ApiKey { get; }

    string? SearchEngineId { get; }

    int? Count { get; }
}