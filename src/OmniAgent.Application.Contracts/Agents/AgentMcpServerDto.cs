using System;
using System.Collections.Generic;
using OmniAgent.Data;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentMcpServerDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Endpoint { get; set; } = null!;

    public AgentMcpTransportType TransportType { get; set; }

    [DisableAuditing]
    public List<NameValueDto>? Headers { get; set; }

    public bool IsActive { get; set; }

    public McpToolApprovalMode ApprovalMode { get; set; }
}