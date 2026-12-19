using System;
using System.Collections.Generic;
using System.Linq;
using MimeKit;

namespace OmniAgent.Agents.Plugins.Email;

public static class EmailMessageBuilder
{
    public const int MaxRecipients = 10;

    public const int MaxSubjectLength = 300;

    public const int MaxBodyLength = 50000;

    public static List<MailboxAddress> ParseRecipients(string? value)
    {
        var addresses = new List<MailboxAddress>();

        foreach (var part in (value ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!MailboxAddress.TryParse(part, out var address) || string.IsNullOrWhiteSpace(address.Address))
            {
                throw new ArgumentException($"Invalid email address: {part}");
            }

            addresses.Add(address);
        }

        return addresses;
    }

    public static MimeMessage Build(
        string from,
        string to,
        string? cc,
        string subject,
        string body,
        string? inReplyTo = null,
        string? references = null)
    {
        var toAddresses = ParseRecipients(to);
        var ccAddresses = ParseRecipients(cc);

        if (toAddresses.Count == 0)
        {
            throw new ArgumentException("At least one recipient is required", nameof(to));
        }

        if (toAddresses.Count + ccAddresses.Count > MaxRecipients)
        {
            throw new ArgumentException($"At most {MaxRecipients} recipients are allowed", nameof(to));
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new ArgumentException("The email body is required", nameof(body));
        }

        if (body.Length > MaxBodyLength)
        {
            throw new ArgumentException($"The email body exceeds {MaxBodyLength} characters", nameof(body));
        }

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.AddRange(toAddresses);
        message.Cc.AddRange(ccAddresses);
        message.Subject = UntrustedTextConverter.CleanHeader(subject, MaxSubjectLength);
        message.Body = new TextPart("plain") { Text = body };

        if (!string.IsNullOrWhiteSpace(inReplyTo))
        {
            message.InReplyTo = inReplyTo;
            message.References.AddRange(
                (references ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Append(inReplyTo)
                .Distinct()
                .TakeLast(20)
            );
        }

        return message;
    }

    public static MimeMessage BuildReply(string from, EmailMessageData original, string body)
    {
        var replyAddress = ParseRecipients(original.ReplyAddress).FirstOrDefault()
                           ?? throw new ArgumentException("The original email has no reply address");

        if (string.Equals(replyAddress.Address, MailboxAddress.Parse(from).Address, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing to reply to the account's own address");
        }

        var subject = original.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
            ? original.Subject
            : $"Re: {original.Subject}";

        return Build(from, replyAddress.Address, null, subject, body, original.MessageId, original.References);
    }
}