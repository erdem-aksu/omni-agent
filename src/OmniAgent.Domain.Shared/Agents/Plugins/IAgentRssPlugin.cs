namespace OmniAgent.Agents.Plugins;

public interface IAgentRssPlugin : IAgentPlugin
{
    int MaxItems { get; }

    int MaxSummaryLength { get; }
}