using OmniAgent.Agents.Plugins;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Approvals;

/// <summary>
/// A server side way to ask approvers. Agents never get the channel's settings, so they can neither
/// receive nor fabricate the decisions read through it.
/// </summary>
public interface IApprovalChannel
{
    string Name { get; }

    ILocalizableString UserIdLabel { get; }

    ILocalizableString RecipientIdLabel { get; }

    ILocalizableString? ApproversHelp { get; }

    bool IsValidApprover(string userId, string recipientId);

    string? GetAccountId(AgentPluginConfigurationDictionary settings);

    IApprovalChannelSession Open(AgentPluginConfigurationDictionary settings);
}