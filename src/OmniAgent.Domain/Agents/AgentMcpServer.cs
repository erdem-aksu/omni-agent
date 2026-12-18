using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentMcpServer : FullAuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string Name { get; set; } = null!;

    public string Endpoint { get; set; } = null!;

    public AgentMcpTransportType TransportType { get; set; }

    [NotMapped]
    [DisableAuditing]
    public List<NameValue>? Headers { get; set; }

    public bool IsActive { get; set; }

    public McpToolApprovalMode ApprovalMode { get; set; }

    public Agent Agent { get; set; } = null!;

    public AgentMcpServer()
    {
    }

    public AgentMcpServer(Guid id) : base(id)
    {
    }
}