namespace OmniAgent.Agents.Approvals;

public class ApprovalChannelResponse
{
    public required string ReplyToken { get; init; }

    public string? Nonce { get; init; }

    public bool Approved { get; init; }

    public string? UserId { get; init; }

    public string? RecipientId { get; init; }

    public string? ExternalMessageId { get; init; }
}