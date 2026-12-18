using Volo.Abp.Localization;

namespace OmniAgent.Agents.Approvals;

public record ApprovalChannelSettingDefinition(string Name, ILocalizableString DisplayName, bool IsSecret);