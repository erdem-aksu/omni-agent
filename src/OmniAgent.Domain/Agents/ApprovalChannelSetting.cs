using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

[DisableAuditing]
public class ApprovalChannelSetting : CreationAuditedEntity<Guid>
{
    public string Channel { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string EncryptedValue { get; set; } = null!;

    public ApprovalChannelSetting()
    {
    }

    public ApprovalChannelSetting(Guid id) : base(id)
    {
    }
}