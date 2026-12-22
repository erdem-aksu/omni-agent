using System;
using System.Security.Cryptography;
using System.Text;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents.Approvals;

public record ApprovalChannelAccount(IApprovalChannel Channel, AgentPluginConfigurationDictionary Settings, string AccountId)
{
    public string Key { get; } =
        $"{Channel.Name}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', Settings.Values))))}";
}