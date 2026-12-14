using System;

namespace OmniAgent.ElasticSearch;

public class ElasticSearchOptions
{
    public Uri? Node { get; set; }

    public Uri[]? Nodes { get; set; }

    public string? IndexPrefix { get; set; }
}