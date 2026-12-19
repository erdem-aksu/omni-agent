using System;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace OmniAgent.Agents.Plugins.Email;

public class MailKitEmailGateway : IEmailGateway
{
    private readonly EmailAccountOptions _options;

    public MailKitEmailGateway(EmailAccountOptions options)
    {
        _options = options;
    }

    public static SecureSocketOptions GetSecureSocketOptions(int port) =>
        port is 993 or 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

    public async Task<IEmailMailbox> ConnectAsync(CancellationToken cancellationToken)
    {
        await HttpSecurityValidator.ValidateUrlAsync($"https://{_options.ImapHost}");

        var client = new ImapClient();

        try
        {
            await client.ConnectAsync(
                _options.ImapHost,
                _options.ImapPort,
                GetSecureSocketOptions(_options.ImapPort),
                cancellationToken
            );
            await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);

            return new MailKitEmailMailbox(client, _options.MaxBodyLength);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.SmtpHost))
        {
            throw new InvalidOperationException("SMTP host is not configured");
        }

        await HttpSecurityValidator.ValidateUrlAsync($"https://{_options.SmtpHost}");

        using var client = new SmtpClient();

        await client.ConnectAsync(
            _options.SmtpHost,
            _options.SmtpPort,
            GetSecureSocketOptions(_options.SmtpPort),
            cancellationToken
        );
        await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}