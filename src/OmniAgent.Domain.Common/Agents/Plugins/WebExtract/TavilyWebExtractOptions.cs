using System.Net.Http;

namespace OmniAgent.Agents.Plugins.WebExtract;

public class TavilyWebExtractOptions
{
    public required HttpClient HttpClient { get; set; }

    public int MaxLength { get; set; } = 10000;

    public bool IncludeImages { get; set; }
}