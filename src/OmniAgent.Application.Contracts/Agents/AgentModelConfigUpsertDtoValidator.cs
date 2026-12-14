using System;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentModelConfigUpsertDtoValidator : FluentValidatorBase<AgentModelConfigUpsertDto>
{
    public AgentModelConfigUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Type).NotEmpty().WithName(L["ModelProviderType"]);
        RuleFor(t => t.Model).NotEmpty().WithName(L["Model"]);
        RuleFor(t => t.MaxInputTokens).GreaterThan(0).LessThanOrEqualTo(200000).WithName(L["MaxInputTokens"]);
        RuleFor(t => t.MaxOutputTokens).GreaterThan(0).LessThanOrEqualTo(200000).WithName(L["MaxOutputTokens"]);
        RuleFor(t => t.Temperature).GreaterThanOrEqualTo(-2).LessThanOrEqualTo(2).WithName(L["ModelTemperature"]);
        RuleFor(t => t.TopP).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1).WithName(L["TopP"]);
        RuleFor(t => t.FrequencyPenalty).GreaterThanOrEqualTo(-2).LessThanOrEqualTo(2).WithName(L["FrequencyPenalty"]);
        RuleFor(t => t.PresencePenalty).GreaterThanOrEqualTo(-2).LessThanOrEqualTo(2).WithName(L["PresencePenalty"]);
        RuleFor(t => t.Endpoint).Must(x => Uri.TryCreate(x, UriKind.Absolute, out _)).When(x => !string.IsNullOrEmpty(x.Endpoint)).WithName(L["ModelEndpoint"]);
        When(
            dto => dto.Type == AgentModelProviderIds.Ollama || dto.Type == AgentModelProviderIds.AzureOpenAI,
            () => { RuleFor(t => t.Endpoint).NotEmpty().When(x => !x.Id.HasValue || x.Id == Guid.Empty).WithName(L["ModelEndpoint"]); }
        );
        RuleFor(t => t.ImageModel).NotEmpty().When(x => !string.IsNullOrEmpty(x.ImageType)).WithName(L["ImageModel"]);
        RuleFor(t => t.ImageApiKey).NotEmpty().When(x => !string.IsNullOrEmpty(x.ImageType) && (!x.Id.HasValue || x.Id == Guid.Empty)).WithName(L["ImageModelApiKey"]);
        RuleFor(t => t.ImageEndpoint).Must(x => Uri.TryCreate(x, UriKind.Absolute, out _)).When(x => !string.IsNullOrEmpty(x.ImageEndpoint)).WithName(L["ImageModelEndpoint"]);
        RuleFor(t => t.VideoModel).NotEmpty().When(x => !string.IsNullOrEmpty(x.VideoType)).WithName(L["VideoModel"]);
        RuleFor(t => t.VideoApiKey).NotEmpty().When(x => !string.IsNullOrEmpty(x.VideoType) && (!x.Id.HasValue || x.Id == Guid.Empty)).WithName(L["VideoModelApiKey"]);
        RuleFor(t => t.VideoEndpoint).Must(x => Uri.TryCreate(x, UriKind.Absolute, out _)).When(x => !string.IsNullOrEmpty(x.VideoEndpoint)).WithName(L["VideoModelEndpoint"]);
        RuleFor(t => t.EmbeddingModel).NotEmpty().When(x => !string.IsNullOrEmpty(x.EmbeddingType)).WithName(L["EmbeddingModel"]);
        RuleFor(t => t.EmbeddingApiKey).NotEmpty().When(x => !string.IsNullOrEmpty(x.EmbeddingType) && x.EmbeddingType != AgentModelProviderIds.Ollama && (!x.Id.HasValue || x.Id == Guid.Empty)).WithName(L["EmbeddingModelApiKey"]);
        RuleFor(t => t.EmbeddingDimension).GreaterThan(0).LessThanOrEqualTo(4096).When(x => !string.IsNullOrEmpty(x.EmbeddingType)).WithName(L["EmbeddingDimension"]);
        RuleFor(t => t.EmbeddingEndpoint).Must(x => Uri.TryCreate(x, UriKind.Absolute, out _)).When(x => !string.IsNullOrEmpty(x.EmbeddingEndpoint)).WithName(L["EmbeddingModelEndpoint"]);
        RuleFor(t => t.AudioModel).NotEmpty().When(x => !string.IsNullOrEmpty(x.AudioType)).WithName(L["AudioModel"]);
        RuleFor(t => t.AudioApiKey).NotEmpty().When(x => !string.IsNullOrEmpty(x.AudioType) && (!x.Id.HasValue || x.Id == Guid.Empty)).WithName(L["ModelApiKey"]);
        RuleFor(t => t.AudioEndpoint).Must(x => Uri.TryCreate(x, UriKind.Absolute, out _)).When(x => !string.IsNullOrEmpty(x.AudioEndpoint)).WithName(L["ModelEndpoint"]);
        RuleFor(t => t.ChatSystemPrompt).MaximumLength(32768).WithName(L["ChatSystemPrompt"]);

        AddExtraPropertyValidation();
    }
}