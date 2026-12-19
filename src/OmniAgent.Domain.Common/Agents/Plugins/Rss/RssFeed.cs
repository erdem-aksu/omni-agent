using System;
using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Rss;

public record RssFeed(string? Title, string? Link, List<RssItem> Items);

public record RssItem(
    string? Id,
    string Title,
    string? Link,
    DateTime? PublishedUtc,
    string? Author,
    string Summary);