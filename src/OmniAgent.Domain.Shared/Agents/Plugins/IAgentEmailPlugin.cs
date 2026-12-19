namespace OmniAgent.Agents.Plugins;

public interface IAgentEmailPlugin : IAgentPlugin
{
    string ImapHost { get; }

    int ImapPort { get; }

    string? SmtpHost { get; }

    int SmtpPort { get; }

    string Username { get; }

    string Password { get; }

    string? FromAddress { get; }

    string Folder { get; }

    bool UnreadOnly { get; }

    int PollIntervalSeconds { get; }

    int MaxBodyLength { get; }
}