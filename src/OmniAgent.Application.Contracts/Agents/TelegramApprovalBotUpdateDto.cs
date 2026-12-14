using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class TelegramApprovalBotUpdateDto
{
    [DisableAuditing]
    public string? Token { get; set; }
}