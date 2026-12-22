namespace OmniAgent.Agents;

public static class AgentClientConsts
{
    public const string ClientId = "OmniAgent_Agent";

    public const string HeaderName = "X-OmniAgent-Agent-Token";

    /// <summary>
    /// Sent by agents that read every attachment of a chat run; older agents read only the first one.
    /// </summary>
    public const string MultipleAttachmentsHeaderName = "X-OmniAgent-Multiple-Attachments";

    public const string ClaimType = "omniagent_agent_id";
}