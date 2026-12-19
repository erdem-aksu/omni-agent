using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using OmniAgent.Agents.Plugins.Rss;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class RssFeedReaderTests
{
    private const string Rss = """
        <?xml version="1.0" encoding="utf-8"?>
        <rss version="2.0" xmlns:dc="http://purl.org/dc/elements/1.1/">
          <channel>
            <title>Example Blog</title>
            <link>https://example.com/</link>
            <item>
              <title>First post</title>
              <link>https://example.com/first</link>
              <guid>post-1</guid>
              <pubDate>Mon, 02 Jan 2006 15:04:05 GMT</pubDate>
              <dc:creator>Alice</dc:creator>
              <description><![CDATA[<p>Hello <b>world</b></p><script>alert(1)</script>]]></description>
            </item>
            <item>
              <title>Second post</title>
              <link>javascript:alert(1)</link>
              <description>Plain summary</description>
            </item>
            <item><title>Third post</title></item>
          </channel>
        </rss>
        """;

    private const string Atom = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <title>Atom Feed</title>
          <link rel="self" href="https://example.com/feed.atom"/>
          <link rel="alternate" href="https://example.com/"/>
          <entry>
            <title>Entry one</title>
            <id>urn:uuid:1</id>
            <link rel="alternate" href="https://example.com/one"/>
            <updated>2026-03-04T05:06:07Z</updated>
            <author><name>Bob</name></author>
            <summary>An entry</summary>
          </entry>
        </feed>
        """;

    private static Stream ToStream(string xml) => new MemoryStream(Encoding.UTF8.GetBytes(xml));

    [Fact]
    public void Parse_Should_Read_Rss_Items_As_Safe_Plain_Text()
    {
        var feed = RssFeedReader.Parse(ToStream(Rss), 10, 500);

        feed.Title.ShouldBe("Example Blog");
        feed.Link.ShouldBe("https://example.com/");
        feed.Items.Count.ShouldBe(3);

        var first = feed.Items[0];
        first.Title.ShouldBe("First post");
        first.Id.ShouldBe("post-1");
        first.Link.ShouldBe("https://example.com/first");
        first.Author.ShouldBe("Alice");
        first.PublishedUtc.ShouldBe(new DateTime(2006, 1, 2, 15, 4, 5, DateTimeKind.Utc));
        first.Summary.ShouldBe("Hello world");

        feed.Items[1].Link.ShouldBeNull();
        feed.Items[1].Summary.ShouldBe("Plain summary");
        feed.Items[2].Summary.ShouldBeEmpty();
        feed.Items[2].PublishedUtc.ShouldBeNull();
    }

    [Fact]
    public void Parse_Should_Read_Atom_Entries()
    {
        var feed = RssFeedReader.Parse(ToStream(Atom), 10, 500);

        feed.Title.ShouldBe("Atom Feed");
        feed.Link.ShouldBe("https://example.com/");

        var entry = feed.Items.ShouldHaveSingleItem();
        entry.Id.ShouldBe("urn:uuid:1");
        entry.Link.ShouldBe("https://example.com/one");
        entry.Author.ShouldBe("Bob");
        entry.Summary.ShouldBe("An entry");
        entry.PublishedUtc.ShouldBe(new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc));
    }

    [Fact]
    public void Parse_Should_Limit_Items_And_Summary_Length()
    {
        var feed = RssFeedReader.Parse(ToStream(Rss), 1, 500);
        feed.Items.Count.ShouldBe(1);

        var longFeed = RssFeedReader.Parse(
            ToStream($"<rss><channel><item><title>t</title><description>{new string('a', 1000)}</description></item></channel></rss>"),
            5,
            100
        );
        longFeed.Items[0].Summary.Length.ShouldBeLessThan(120);
    }

    [Fact]
    public void Parse_Should_Reject_Dtd_And_Entity_Expansion()
    {
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE rss [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;">]>
            <rss><channel><title>&b;</title></channel></rss>
            """;

        Should.Throw<XmlException>(() => RssFeedReader.Parse(ToStream(xml), 5, 100));
    }

    [Fact]
    public void Parse_Should_Reject_External_Entities()
    {
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE rss [<!ENTITY x SYSTEM "file:///etc/passwd">]>
            <rss><channel><title>&x;</title></channel></rss>
            """;

        Should.Throw<XmlException>(() => RssFeedReader.Parse(ToStream(xml), 5, 100));
    }

    [Fact]
    public void Parse_Should_Reject_Documents_That_Are_Not_Feeds()
    {
        Should.Throw<InvalidOperationException>(() => RssFeedReader.Parse(ToStream("<html><body>hi</body></html>"), 5, 100));
    }

    [Fact]
    public async Task ReadAsync_Should_Fetch_And_Parse()
    {
        using var client = new HttpClient(new StubHandler(new StringContent(Rss, Encoding.UTF8, "application/rss+xml")));

        var feed = await new RssFeedReader(client).ReadAsync("https://example.com/feed.xml", 2, 500, CancellationToken.None);

        feed.Items.Count.ShouldBe(2);
    }

    [Fact]
    public async Task ReadAsync_Should_Reject_Oversized_Responses_Without_A_Content_Length()
    {
        using var client = new HttpClient(new StubHandler(new StreamContent(new RepeatingStream(RssFeedReader.MaxFeedBytes + 1024))));

        await Should.ThrowAsync<InvalidOperationException>(
            () => new RssFeedReader(client).ReadAsync("https://example.com/feed.xml", 5, 100, CancellationToken.None)
        );
    }

    [Fact]
    public async Task ReadAsync_Should_Reject_Responses_That_Declare_A_Too_Large_Length()
    {
        var content = new StringContent(Rss);
        content.Headers.ContentLength = RssFeedReader.MaxFeedBytes + 1;
        using var client = new HttpClient(new StubHandler(content));

        await Should.ThrowAsync<InvalidOperationException>(
            () => new RssFeedReader(client).ReadAsync("https://example.com/feed.xml", 5, 100, CancellationToken.None)
        );
    }

    [Fact]
    public async Task ReadAsync_Should_Throw_On_Error_Status()
    {
        using var client = new HttpClient(new StubHandler(new StringContent("nope"), HttpStatusCode.NotFound));

        await Should.ThrowAsync<HttpRequestException>(
            () => new RssFeedReader(client).ReadAsync("https://example.com/feed.xml", 5, 100, CancellationToken.None)
        );
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpContent _content;
        private readonly HttpStatusCode _statusCode;

        public StubHandler(HttpContent content, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            _content = content;
            _statusCode = statusCode;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(_statusCode) { Content = _content });
    }

    private sealed class RepeatingStream : Stream
    {
        private long _remaining;

        public RepeatingStream(long length)
        {
            _remaining = length;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = (int) Math.Min(count, _remaining);
            Array.Fill(buffer, (byte) 'a', offset, read);
            _remaining -= read;

            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}