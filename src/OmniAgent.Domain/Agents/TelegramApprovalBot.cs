using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

[DisableAuditing]
public class TelegramApprovalBot : CreationAuditedEntity<Guid>
{
    public string EncryptedToken { get; set; } = null!;

    public TelegramApprovalBot()
    {
    }

    public TelegramApprovalBot(Guid id) : base(id)
    {
    }
}