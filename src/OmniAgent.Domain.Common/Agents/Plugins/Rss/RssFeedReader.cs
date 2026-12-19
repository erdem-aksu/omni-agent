using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace OmniAgent.Agents.Plugins.Rss;

public class RssFeedReader
{
    public const int MaxFeedBytes = 2 * 1024 * 1024;

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _httpClient;

    public RssFeedReader(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<RssFeed> ReadAsync(string url, int maxItems, int maxSummaryLength, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8");

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > MaxFeedBytes)
        {
            throw new InvalidOperationException($"The feed is larger than {MaxFeedBytes / 1024 / 1024} MB");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var buffer = new MemoryStream();
        await CopyWithLimitAsync(stream, buffer, timeout.Token);
        buffer.Position = 0;

        return Parse(buffer, maxItems, maxSummaryLength);
    }

    public static RssFeed Parse(Stream stream, int maxItems, int maxSummaryLength)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 0,
            MaxCharactersInDocument = MaxFeedBytes * 2L,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true
        };

        using var reader = XmlReader.Create(stream, settings);
        var root = XDocument.Load(reader, LoadOptions.None).Root
                   ?? throw new InvalidOperationException("The document is empty");

        var rootName = root.Name.LocalName;

        if (rootName is not ("rss" or "feed" or "RDF"))
        {
            throw new InvalidOperationException("The document is not an RSS or Atom feed");
        }

        var isAtom = rootName == "feed";
        var channel = isAtom ? root : Child(root, "channel");
        var itemParent = rootName == "rss" ? channel : root;

        var items = (itemParent?.Elements() ?? [])
            .Where(x => x.Name.LocalName == (isAtom ? "entry" : "item"))
            .Take(maxItems)
            .Select(x => ToItem(x, isAtom, maxSummaryLength))
            .ToList();

        return new RssFeed(
            UntrustedTextConverter.CleanOptionalHeader(Child(channel, "title")?.Value, 300),
            channel == null ? null : GetLink(channel, isAtom),
            items
        );
    }

    private static async Task CopyWithLimitAsync(Stream source, Stream destination, CancellationToken cancellationToken)
    {
        var buffer = new byte[16 * 1024];
        var total = 0;

        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > MaxFeedBytes)
            {
                throw new InvalidOperationException($"The feed is larger than {MaxFeedBytes / 1024 / 1024} MB");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private static RssItem ToItem(XElement element, bool isAtom, int maxSummaryLength)
    {
        var summary = Child(element, isAtom ? "summary" : "description")?.Value
                      ?? Child(element, "content")?.Value
                      ?? Child(element, "encoded")?.Value;

        return new RssItem(
            UntrustedTextConverter.CleanOptionalHeader(Child(element, isAtom ? "id" : "guid")?.Value, 500),
            UntrustedTextConverter.CleanHeader(Child(element, "title")?.Value, 300),
            GetLink(element, isAtom),
            ParseDate(Child(element, isAtom ? "updated" : "pubDate")?.Value ?? Child(element, "date")?.Value ?? Child(element, "published")?.Value),
            UntrustedTextConverter.CleanOptionalHeader(
                isAtom ? Child(Child(element, "author"), "name")?.Value : Child(element, "creator")?.Value ?? Child(element, "author")?.Value,
                200
            ),
            UntrustedTextConverter.ToPlainText(null, summary, maxSummaryLength)
        );
    }

    private static string? GetLink(XElement element, bool isAtom)
    {
        var link = isAtom
            ? element.Elements()
                .Where(x => x.Name.LocalName == "link")
                .OrderBy(x => (string?) x.Attribute("rel") is null or "alternate" ? 0 : 1)
                .Select(x => (string?) x.Attribute("href"))
                .FirstOrDefault()
            : Child(element, "link")?.Value;

        return Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri.AbsoluteUri
            : null;
    }

    private static DateTime? ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date.UtcDateTime
            : null;

    private static XElement? Child(XElement? element, string localName) =>
        element?.Elements().FirstOrDefault(x => x.Name.LocalName == localName);
}