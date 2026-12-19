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

    public string? ApiEndpoint { get; set; }

    public string? WebEndpoint { get; set; }

    public string? DockerNetwork { get; set; }

    public string? ContainerImage { get; set; }

    public string? RegistryServerAddress { get; set; }

    public string? RegistryUsername { get; set; }

    [DisableAuditing]
    public string? RegistryPassword { get; set; }

    public int MaxAgents { get; set; }

    public List<string> Tags { get; set; } = [];

    public bool ReassignAgents { get; set; }

    public string ConcurrencyStamp { get; set; } = null!;
}