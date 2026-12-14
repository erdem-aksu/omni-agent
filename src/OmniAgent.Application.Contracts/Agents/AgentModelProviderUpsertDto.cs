using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AgentModelProviderUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Slug { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string ProtocolKind { get; set; } = AgentModelProtocolIds.OpenAICompatible;

    public string? DefaultEndpoint { get; set; }

    public string? ModelsEndpoint { get; set; }

    public AgentModelModality Modalities { get; set; } = AgentModelModality.Language;

    public bool IsEnabled { get; set; } = true;

    public bool SupportsFunctionCalling { get; set; } = true;

    public bool SupportsStreaming { get; set; } = true;

    public int ContextLength { get; set; }

    public List<AgentModelProviderFieldUpsertDto> Fields { get; set; } = [];
}