namespace OmniAgent.Agents.Plugins;

public interface IAgentWebExtractPlugin : IAgentPlugin
{
    string? ExtractProvider { get; }

    string? ApiKey { get; }

    int? MaxLength { get; }
}