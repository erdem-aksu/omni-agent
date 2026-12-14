using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Nodes;

public class NodeUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string Name { get; set; } = null!;

    public NodeKind Kind { get; set; }

    public string? Host { get; set; }

    [DisableAuditing]
    public string? Config { get; set; }

    public int MaxAgents { get; set; }

    public List<string> Tags { get; set; } = [];

    public bool ReassignAgents { get; set; }

    public string ConcurrencyStamp { get; set; } = null!;
}