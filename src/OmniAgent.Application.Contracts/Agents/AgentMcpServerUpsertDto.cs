using System;
using System.Collections.Generic;
using OmniAgent.Data;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AgentMcpServerUpsertDto : EntityDto<Guid?>
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Endpoint { get; set; } = null!;

    public AgentMcpTransportType TransportType { get; set; }

    // Null keeps the saved headers, an empty list clears them, and an empty value keeps the saved value of that header.
    [DisableAuditing]
    public List<NameValueDto>? Headers { get; set; }

    public bool IsActive { get; set; } = true;

    public McpToolApprovalMode ApprovalMode { get; set; } = McpToolApprovalMode.Destructive;

    public Guid? OAuthStateKey { get; set; }
}