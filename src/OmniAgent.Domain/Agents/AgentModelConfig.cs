using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentModelConfig : FullAuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string Type { get; set; } = AgentModelProviderIds.OpenAI;

    public string? Model { get; set; }

    public int MaxInputTokens { get; set; }

    public int MaxOutputTokens { get; set; }

    public string? ChatSystemPrompt { get; set; }

    public double Temperature { get; set; }

    public double TopP { get; set; }

    public double FrequencyPenalty { get; set; }

    public double PresencePenalty { get; set; }

    [DisableAuditing]
    public string? ApiKey { get; set; }

    [DisableAuditing]
    public string? ApiSecret { get; set; }

    public string? Endpoint { get; set; }

    public string? ImageType { get; set; }

    public string? ImageModel { get; set; }

    [DisableAuditing]
    public string? ImageApiKey { get; set; }

    [DisableAuditing]
    public string? ImageApiSecret { get; set; }

    public string? ImageEndpoint { get; set; }

    public string? VideoType { get; set; }

    public string? VideoModel { get; set; }

    [DisableAuditing]
    public string? VideoApiKey { get; set; }

    [DisableAuditing]
    public string? VideoApiSecret { get; set; }

    public string? VideoEndpoint { get; set; }

    public string? AudioType { get; set; }

    public string? AudioModel { get; set; }

    [DisableAuditing]
    public string? AudioApiKey { get; set; }

    [DisableAuditing]
    public string? AudioApiSecret { get; set; }

    public string? AudioEndpoint { get; set; }

    public string? EmbeddingType { get; set; }

    public string? EmbeddingModel { get; set; }

    [DisableAuditing]
    public string? EmbeddingApiKey { get; set; }

    [DisableAuditing]
    public string? EmbeddingApiSecret { get; set; }

    public string? EmbeddingEndpoint { get; set; }

    public int EmbeddingDimension { get; set; }

    public Agent Agent { get; set; } = null!;

    public AgentModelConfig()
    {
    }

    public AgentModelConfig(Guid id) : base(id)
    {
    }
}