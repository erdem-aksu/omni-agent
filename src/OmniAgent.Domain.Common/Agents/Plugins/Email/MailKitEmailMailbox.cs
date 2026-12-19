using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;

namespace OmniAgent.Agents.Plugins.Email;

public sealed class MailKitEmailMailbox : IEmailMailbox
{
    private const int MaxPartOctets = 1024 * 1024;

    private const MessageSummaryItems SummaryItems =
        MessageSummaryItems.UniqueId
        | MessageSummaryItems.InternalDate
        | MessageSummaryItems.Envelope
        | MessageSummaryItems.BodyStructure
        | MessageSummaryItems.References;

    private readonly ImapClient _client;
    private readonly int _maxBodyLength;

    private IMailFolder _folder = null!;

    public MailKitEmailMailbox(ImapClient client, int maxBodyLength)
    {
        _client = client;
        _maxBodyLength = maxBodyLength;
    }

    public async Task<EmailFolderInfo> OpenAsync(string folder, CancellationToken cancellationToken)
    {
        _folder = string.Equals(folder, "INBOX", StringComparison.OrdinalIgnoreCase)
            ? _client.Inbox
            : await _client.GetFolderAsync(folder, cancellationToken);

        await _folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);

        var nextUid = _folder.UidNext?.Id
                      ?? (await _folder.SearchAsync(SearchQuery.All, cancellationToken))
                      .Select(x => x.Id)
                      .DefaultIfEmpty(0u)
                      .Max() + 1;

        return new EmailFolderInfo(_folder.UidValidity, nextUid);
    }

    public async Task<List<EmailMessageData>> FetchAfterAsync(
        uint lastUid,
        bool unreadOnly,
        int limit,
        CancellationToken cancellationToken)
    {
        var range = new UniqueIdRange(new UniqueId(lastUid + 1), UniqueId.MaxValue);
        var uids = await _folder.SearchAsync(
            range,
            unreadOnly ? SearchQuery.NotSeen : SearchQuery.All,
            cancellationToken
        );

        return await FetchAsync(
            uids.Where(x => x.Id > lastUid).OrderBy(x => x.Id).Take(limit).ToList(),
            cancellationToken
        );
    }

    public async Task<EmailMessageData?> GetAsync(uint uid, CancellationToken cancellationToken) =>
        (await FetchAsync([new UniqueId(uid)], cancellationToken)).FirstOrDefault();

    public async Task<List<EmailMessageData>> ListRecentAsync(
        int count,
        bool unreadOnly,
        CancellationToken cancellationToken)
    {
        var uids = await _folder.SearchAsync(
            unreadOnly ? SearchQuery.NotSeen : SearchQuery.All,
            cancellationToken
        );

        return await FetchAsync(
            uids.OrderByDescending(x => x.Id).Take(count).ToList(),
            cancellationToken
        );
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_client.IsConnected)
            {
                await _client.DisconnectAsync(true);
            }
        }
        catch
        {
            // ignore
        }

        _client.Dispose();
    }

    private async Task<List<EmailMessageData>> FetchAsync(
        IList<UniqueId> uids,
        CancellationToken cancellationToken)
    {
        var result = new List<EmailMessageData>();

        if (uids.Count == 0)
        {
            return result;
        }

        foreach (var summary in await _folder.FetchAsync(uids, SummaryItems, cancellationToken))
        {
            result.Add(await ToMessageDataAsync(summary, cancellationToken));
        }

        return result;
    }

    private async Task<EmailMessageData> ToMessageDataAsync(IMessageSummary summary, CancellationToken cancellationToken)
    {
        var envelope = summary.Envelope ?? throw new InvalidOperationException($"The server returned no envelope for uid {summary.UniqueId.Id}");
        var from = envelope.From.Mailboxes.FirstOrDefault();
        var replyTo = envelope.ReplyTo.Mailboxes.FirstOrDefault() ?? from;
        var attachments = summary.Attachments.ToList();
        var attachmentNames = attachments
            .Select(x => x.FileName)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => UntrustedTextConverter.CleanHeader(x, 120))
            .Take(20)
            .ToList();

        var text = await ReadPartAsync(summary.UniqueId, summary.TextBody, cancellationToken);
        var html = text == null ? await ReadPartAsync(summary.UniqueId, summary.HtmlBody, cancellationToken) : null;

        return new EmailMessageData(
            summary.UniqueId.Id,
            _folder.FullName,
            UntrustedTextConverter.CleanOptionalHeader(envelope.MessageId, 300),
            UntrustedTextConverter.CleanHeader(from?.Address, 320),
            UntrustedTextConverter.CleanOptionalHeader(from?.Name, 200),
            UntrustedTextConverter.CleanHeader(replyTo?.Address, 320),
            UntrustedTextConverter.CleanHeader(string.Join(", ", envelope.To.Mailboxes.Select(x => x.Address)), 1000),
            UntrustedTextConverter.CleanHeader(envelope.Subject, 300),
            (envelope.Date ?? summary.InternalDate ?? DateTimeOffset.UtcNow).UtcDateTime,
            UntrustedTextConverter.ToPlainText(text, html, _maxBodyLength),
            UntrustedTextConverter.CleanOptionalHeader(envelope.InReplyTo, 300),
            UntrustedTextConverter.CleanOptionalHeader(
                summary.References == null ? null : string.Join(" ", summary.References),
                2000
            ),
            attachments.Count,
            string.Join(", ", attachmentNames)
        );
    }

    private async Task<string?> ReadPartAsync(UniqueId uid, BodyPartText? part, CancellationToken cancellationToken)
    {
        if (part == null || part.Octets > MaxPartOctets)
        {
            return null;
        }

        return await _folder.GetBodyPartAsync(uid, part, cancellationToken) is TextPart textPart
            ? textPart.Text
            : null;
    }
}