using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Approvals;

/// <summary>
/// A server side way to ask approvers. Agents never get the channel's settings, so they can neither
/// receive nor fabricate the decisions read through it.
/// </summary>
public interface IApprovalChannel
{
    string Name { get; }

    ILocalizableString DisplayName { get; }

    ILocalizableString? Description { get; }

    ILocalizableString UserIdLabel { get; }

    ILocalizableString RecipientIdLabel { get; }

    ILocalizableString? ApproversHelp { get; }

    IReadOnlyList<ApprovalChannelSettingDefinition> Settings { get; }

    Task ValidateSettingsAsync(IReadOnlyDictionary<string, string> values);

    bool IsValidApprover(string userId, string recipientId);

    /// <summary>
    /// Returns null when the channel is not configured or must not be used.
    /// </summary>
    Task<IApprovalChannelSession?> OpenAsync(IReadOnlyDictionary<string, string> settings, CancellationToken cancellationToken);
}