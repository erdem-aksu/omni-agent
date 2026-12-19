using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MimeKit;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Plugins.Email;
using OmniAgent.Agents.Plugins.Providers;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class EmailPluginTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "omniagent-email-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static EmailMessageData CreateMessage(
        uint uid,
        string fromAddress = "alice@example.com",
        string subject = "Hello",
        string? messageId = null,
        string? references = null) =>
        new(
            uid,
            "INBOX",
            messageId ?? $"msg-{uid}@example.com",
            fromAddress,
            "Alice",
            fromAddress,
            "me@example.com",
            subject,
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            "body",
            null,
            references,
            0,
            string.Empty
        );

    private EmailInboxPoller CreatePoller(FakeGateway gateway, bool unreadOnly = true) =>
        new(
            gateway,
            new EmailCursorStore(_directory),
            "imap.example.com|me@example.com|INBOX",
            "INBOX",
            unreadOnly,
            TimeSpan.FromSeconds(60)
        );

    [Fact]
    public async Task Poller_Should_Not_Process_Existing_Mail_On_First_Run()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.AddRange([CreateMessage(1), CreateMessage(2)]);
        var published = new List<uint>();

        var count = await CreatePoller(gateway).PollOnceAsync(
            message =>
            {
                published.Add(message.Uid);
                return Task.CompletedTask;
            },
            CancellationToken.None
        );

        count.ShouldBe(0);
        published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Poller_Should_Publish_New_Mail_In_Order_And_Never_Twice()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(1));
        var poller = CreatePoller(gateway);
        var published = new List<uint>();

        Task Publish(EmailMessageData message)
        {
            published.Add(message.Uid);
            return Task.CompletedTask;
        }

        await poller.PollOnceAsync(Publish, CancellationToken.None);

        gateway.Mailbox.Messages.AddRange([CreateMessage(4), CreateMessage(3)]);
        (await poller.PollOnceAsync(Publish, CancellationToken.None)).ShouldBe(2);
        (await poller.PollOnceAsync(Publish, CancellationToken.None)).ShouldBe(0);

        published.ShouldBe([3u, 4u]);
    }

    [Fact]
    public async Task Poller_Should_Resume_From_The_Persisted_Cursor_After_A_Restart()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(1));
        await CreatePoller(gateway).PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);

        gateway.Mailbox.Messages.Add(CreateMessage(2));
        await CreatePoller(gateway).PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);

        var published = new List<uint>();
        gateway.Mailbox.Messages.Add(CreateMessage(3));
        await CreatePoller(gateway).PollOnceAsync(
            message =>
            {
                published.Add(message.Uid);
                return Task.CompletedTask;
            },
            CancellationToken.None
        );

        published.ShouldBe([3u]);
    }

    [Fact]
    public async Task Poller_Should_Retry_A_Message_When_Publishing_Fails()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(1));
        var poller = CreatePoller(gateway);
        await poller.PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);

        gateway.Mailbox.Messages.AddRange([CreateMessage(2), CreateMessage(3)]);
        var published = new List<uint>();

        await Should.ThrowAsync<InvalidOperationException>(
            () => poller.PollOnceAsync(
                message =>
                {
                    if (message.Uid == 3)
                    {
                        throw new InvalidOperationException("hub is down");
                    }

                    published.Add(message.Uid);
                    return Task.CompletedTask;
                },
                CancellationToken.None
            )
        );

        await poller.PollOnceAsync(
            message =>
            {
                published.Add(message.Uid);
                return Task.CompletedTask;
            },
            CancellationToken.None
        );

        published.ShouldBe([2u, 3u]);
    }

    [Fact]
    public async Task Poller_Should_Reset_The_Cursor_When_The_Uid_Validity_Changes()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(5));
        var poller = CreatePoller(gateway);
        await poller.PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);

        gateway.Mailbox.UidValidity = 2;
        gateway.Mailbox.Messages.Clear();
        gateway.Mailbox.Messages.AddRange([CreateMessage(1), CreateMessage(2)]);
        var published = new List<uint>();

        await poller.PollOnceAsync(
            message =>
            {
                published.Add(message.Uid);
                return Task.CompletedTask;
            },
            CancellationToken.None
        );
        gateway.Mailbox.Messages.Add(CreateMessage(3));
        await poller.PollOnceAsync(
            message =>
            {
                published.Add(message.Uid);
                return Task.CompletedTask;
            },
            CancellationToken.None
        );

        published.ShouldBe([3u]);
    }

    [Fact]
    public async Task Poller_Should_Pass_The_Unread_Filter_To_The_Mailbox()
    {
        var gateway = new FakeGateway();

        await CreatePoller(gateway, unreadOnly: false).PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);
        await CreatePoller(gateway, unreadOnly: false).PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);
        await CreatePoller(gateway).PollOnceAsync(_ => Task.CompletedTask, CancellationToken.None);

        gateway.Mailbox.UnreadFilters.ShouldBe([false, true]);
    }

    [Fact]
    public async Task Poller_Should_Back_Off_On_Errors_And_Recover()
    {
        var interval = TimeSpan.FromSeconds(60);

        EmailInboxPoller.GetDelay(interval, 0).ShouldBe(interval);
        EmailInboxPoller.GetDelay(interval, 1).ShouldBe(TimeSpan.FromSeconds(120));
        EmailInboxPoller.GetDelay(interval, 3).ShouldBe(TimeSpan.FromSeconds(480));
        EmailInboxPoller.GetDelay(interval, 50).ShouldBe(TimeSpan.FromMinutes(15));

        var gateway = new FakeGateway { FailConnect = true };
        var errors = new List<Exception>();
        using var cancellation = new CancellationTokenSource();
        var poller = new EmailInboxPoller(
            gateway,
            new EmailCursorStore(_directory),
            "key",
            "INBOX",
            true,
            TimeSpan.FromMilliseconds(1),
            ex =>
            {
                errors.Add(ex);
                cancellation.Cancel();
            }
        );

        await poller.RunAsync(_ => Task.CompletedTask, cancellation.Token);

        errors.Count.ShouldBe(1);
    }

    [Fact]
    public void Cursor_Store_Should_Round_Trip_And_Ignore_A_Corrupt_File()
    {
        var store = new EmailCursorStore(_directory);

        store.Load("key").ShouldBeNull();

        store.Save("key", new EmailCursor(7, 42));
        store.Load("KEY").ShouldBe(new EmailCursor(7, 42));

        foreach (var file in Directory.GetFiles(_directory))
        {
            File.WriteAllText(file, "{ not json");
        }

        store.Load("key").ShouldBeNull();
    }

    [Fact]
    public void Text_Converter_Should_Turn_Html_Into_Safe_Plain_Text()
    {
        const string html = "<html><head><style>p{color:red}</style></head><body><script>alert(1)</script><p>Hello&nbsp;<b>world</b> &amp; friends</p><div>Second<br>line</div></body></html>";

        var text = UntrustedTextConverter.ToPlainText(null, html, 1000);

        text.ShouldContain("Hello");
        text.ShouldContain("world & friends");
        text.ShouldContain("Second\nline");
        text.ShouldNotContain("alert");
        text.ShouldNotContain("color:red");
        text.ShouldNotContain("<");
    }

    [Fact]
    public void Text_Converter_Should_Prefer_Plain_Text_And_Truncate_Long_Bodies()
    {
        UntrustedTextConverter.ToPlainText("plain", "<p>html</p>", 1000).ShouldBe("plain");

        var truncated = UntrustedTextConverter.ToPlainText(new string('a', 5000), null, 100);

        truncated.Length.ShouldBeLessThan(120);
        truncated.ShouldEndWith("[truncated]");
        UntrustedTextConverter.ToPlainText("a\0b\u0007c", null, 100).ShouldBe("a b c");
    }

    [Fact]
    public void Text_Converter_Should_Strip_Line_Breaks_From_Headers()
    {
        UntrustedTextConverter.CleanHeader("Hi\r\nBcc: evil@example.com", 100).ShouldBe("Hi  Bcc: evil@example.com");
        UntrustedTextConverter.CleanOptionalHeader("  ", 100).ShouldBeNull();
    }

    [Fact]
    public void Builder_Should_Validate_Recipients()
    {
        Should.Throw<ArgumentException>(() => EmailMessageBuilder.Build("me@example.com", "not an address", null, "s", "b"));
        Should.Throw<ArgumentException>(() => EmailMessageBuilder.Build("me@example.com", "", null, "s", "b"));
        Should.Throw<ArgumentException>(() => EmailMessageBuilder.Build("me@example.com", "a@example.com", null, "s", " "));
        Should.Throw<ArgumentException>(
            () => EmailMessageBuilder.Build(
                "me@example.com",
                string.Join(",", Enumerable.Range(0, 11).Select(i => $"user{i}@example.com")),
                null,
                "s",
                "b"
            )
        );

        var message = EmailMessageBuilder.Build("me@example.com", "a@example.com; b@example.com", "c@example.com", "s", "b");

        message.To.Mailboxes.Select(x => x.Address).ShouldBe(["a@example.com", "b@example.com"]);
        message.Cc.Mailboxes.Select(x => x.Address).ShouldBe(["c@example.com"]);
    }

    [Fact]
    public void Builder_Should_Not_Allow_Header_Injection_Through_The_Subject()
    {
        var message = EmailMessageBuilder.Build("me@example.com", "a@example.com", null, "Hi\r\nBcc: evil@example.com", "b");

        message.Bcc.Count.ShouldBe(0);
        message.Subject!.ShouldNotContain("\n");
        message.Subject!.ShouldNotContain("\r");
    }

    [Fact]
    public void Builder_Should_Keep_The_Thread_When_Replying()
    {
        var original = CreateMessage(9, "bob@example.com", "Question", "orig@example.com", "first@example.com");

        var reply = EmailMessageBuilder.BuildReply("me@example.com", original, "Answer");

        reply.To.Mailboxes.Single().Address.ShouldBe("bob@example.com");
        reply.Subject.ShouldBe("Re: Question");
        reply.InReplyTo.ShouldBe("orig@example.com");
        reply.References.ShouldBe(["first@example.com", "orig@example.com"]);

        EmailMessageBuilder.BuildReply("me@example.com", original with { Subject = "Re: Question" }, "x").Subject.ShouldBe("Re: Question");
    }

    [Fact]
    public void Builder_Should_Refuse_To_Reply_To_Its_Own_Address()
    {
        var original = CreateMessage(1, "ME@example.com");

        Should.Throw<InvalidOperationException>(() => EmailMessageBuilder.BuildReply("me@example.com", original, "loop"));
    }

    [Theory]
    [InlineData(993, MailKit.Security.SecureSocketOptions.SslOnConnect)]
    [InlineData(465, MailKit.Security.SecureSocketOptions.SslOnConnect)]
    [InlineData(143, MailKit.Security.SecureSocketOptions.StartTls)]
    [InlineData(587, MailKit.Security.SecureSocketOptions.StartTls)]
    public void Gateway_Should_Never_Fall_Back_To_Plain_Text(int port, MailKit.Security.SecureSocketOptions expected) =>
        MailKitEmailGateway.GetSecureSocketOptions(port).ShouldBe(expected);

    [Fact]
    public async Task Plugin_Should_Send_Reply_And_Read_Through_The_Gateway()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(4, "bob@example.com", "Question"));
        var plugin = await CreatePluginAsync(gateway);

        (await plugin.SendEmailAsync("a@example.com", "Hi", "Body", "c@example.com")).ShouldContain("a@example.com");
        (await plugin.ReplyToEmailAsync(4, "Answer")).ShouldContain("bob@example.com");
        (await plugin.ReadEmailAsync(4)).Subject.ShouldBe("Question");
        (await plugin.ListEmailsAsync(500, false)).Count.ShouldBe(1);

        gateway.Sent.Count.ShouldBe(2);
        gateway.Sent[0].From.Mailboxes.Single().Address.ShouldBe("me@example.com");
        gateway.Sent[1].Subject.ShouldBe("Re: Question");
        gateway.Mailbox.OpenedFolders.ShouldAllBe(x => x == "INBOX");

        await Should.ThrowAsync<InvalidOperationException>(() => plugin.ReplyToEmailAsync(99, "x"));
    }

    [Fact]
    public async Task Plugin_Should_Cap_Preview_Length_When_Listing()
    {
        var gateway = new FakeGateway();
        gateway.Mailbox.Messages.Add(CreateMessage(1) with { BodyText = new string('x', 2000) });
        var plugin = await CreatePluginAsync(gateway);

        (await plugin.ListEmailsAsync()).Single().BodyText.Length.ShouldBeLessThan(400);
    }

    [Fact]
    public async Task Plugin_Should_Expose_Configuration_With_Defaults()
    {
        var plugin = await CreatePluginAsync(new FakeGateway());

        plugin.Folder.ShouldBe("INBOX");
        plugin.UnreadOnly.ShouldBeTrue();
        plugin.PollIntervalSeconds.ShouldBe(60);
        plugin.MaxBodyLength.ShouldBe(4000);
        plugin.ImapPort.ShouldBe(993);
        plugin.SmtpPort.ShouldBe(587);
    }

    [Fact]
    public async Task Plugin_Should_Refuse_To_Listen_Without_An_Account()
    {
        var plugin = new TestEmailPlugin(new FakeGateway());
        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = new AgentPluginConfigurationDictionary(),
                Definition = null!,
                Kernel = null!
            }
        );

        Should.Throw<InvalidOperationException>(() => plugin.StartListeningAsync(null!, CancellationToken.None));
    }

    [Fact]
    public void Event_Data_Should_Only_Use_Fields_The_Definition_Declares()
    {
        var eventData = AgentEmailPlugin.ToEventData(CreateMessage(3));
        var declared = new List<string>();
        new AgentEmailPluginDefinitionProvider().Define(new CollectingContext(declared));

        declared.Order().ShouldBe(eventData.Keys.Select(x => $"EventData.{x}").Order());
        eventData["Uid"].ShouldBe("3");
        eventData["Date"].ShouldBe("2026-01-01T00:00:00.0000000Z");
    }

    private static async Task<TestEmailPlugin> CreatePluginAsync(FakeGateway gateway)
    {
        var plugin = new TestEmailPlugin(gateway);
        var configuration = new AgentPluginConfigurationDictionary
        {
            ["ImapHost"] = "imap.example.com",
            ["SmtpHost"] = "smtp.example.com",
            ["Username"] = "me@example.com",
            ["Password"] = "secret"
        };

        await plugin.InitializeAsync(
            new AgentKernelPluginContext
            {
                Configuration = configuration,
                Definition = null!,
                Kernel = null!
            }
        );

        return plugin;
    }

    private sealed class CollectingContext : IAgentPluginDefinitionContext
    {
        private readonly List<string> _eventDataFields;

        public CollectingContext(List<string> eventDataFields)
        {
            _eventDataFields = eventDataFields;
        }

        public void Add(AgentPluginDefinition definition) =>
            _eventDataFields.AddRange(definition.EventDefinitions.SelectMany(x => x.EventDataFields));
    }

    private sealed class TestEmailPlugin : AgentEmailPlugin
    {
        private readonly IEmailGateway _gateway;

        public TestEmailPlugin(IEmailGateway gateway)
        {
            _gateway = gateway;
        }

        protected override IEmailGateway CreateGateway() => _gateway;
    }

    private sealed class FakeGateway : IEmailGateway
    {
        public FakeMailbox Mailbox { get; } = new();

        public List<MimeMessage> Sent { get; } = [];

        public bool FailConnect { get; init; }

        public Task<IEmailMailbox> ConnectAsync(CancellationToken cancellationToken) =>
            FailConnect
                ? throw new InvalidOperationException("network down")
                : Task.FromResult<IEmailMailbox>(Mailbox);

        public Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
        {
            Sent.Add(message);

            return Task.CompletedTask;
        }
    }

    private sealed class FakeMailbox : IEmailMailbox
    {
        public uint UidValidity { get; set; } = 1;

        public List<EmailMessageData> Messages { get; } = [];

        public List<bool> UnreadFilters { get; } = [];

        public List<string> OpenedFolders { get; } = [];

        public Task<EmailFolderInfo> OpenAsync(string folder, CancellationToken cancellationToken)
        {
            OpenedFolders.Add(folder);

            return Task.FromResult(new EmailFolderInfo(UidValidity, Messages.Select(x => x.Uid).DefaultIfEmpty(0u).Max() + 1));
        }

        public Task<List<EmailMessageData>> FetchAfterAsync(
            uint lastUid,
            bool unreadOnly,
            int limit,
            CancellationToken cancellationToken)
        {
            if (UnreadFilters.Count == 0 || UnreadFilters[^1] != unreadOnly)
            {
                UnreadFilters.Add(unreadOnly);
            }

            return Task.FromResult(Messages.Where(x => x.Uid > lastUid).Take(limit).ToList());
        }

        public Task<EmailMessageData?> GetAsync(uint uid, CancellationToken cancellationToken) =>
            Task.FromResult(Messages.FirstOrDefault(x => x.Uid == uid));

        public Task<List<EmailMessageData>> ListRecentAsync(
            int count,
            bool unreadOnly,
            CancellationToken cancellationToken) =>
            Task.FromResult(Messages.OrderByDescending(x => x.Uid).Take(count).ToList());

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}