namespace OmniAgent.Agents.Plugins.Email;

public record EmailAccountOptions(
    string ImapHost,
    int ImapPort,
    string? SmtpHost,
    int SmtpPort,
    string Username,
    string Password,
    string FromAddress,
    int MaxBodyLength);