using System;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentModelProviderUpsertDtoValidator : FluentValidatorBase<AgentModelProviderUpsertDto>
{
    public AgentModelProviderUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Slug)
            .NotEmpty()
            .MaximumLength(64)
            .Matches("^[a-z0-9][a-z0-9-_]*$")
            .WithName(L["ModelProviderSlug"]);
        RuleFor(t => t.DisplayName).NotEmpty().MaximumLength(128).WithName(L["Name"]);
        RuleFor(t => t.Description).MaximumLength(1024);
        RuleFor(t => t.ProtocolKind).NotEmpty().WithName(L["ModelProviderProtocol"]);
        RuleFor(t => t.DefaultEndpoint)
            .Must(x => Uri.TryCreate(x, UriKind.Absolute, out _))
            .When(x => !string.IsNullOrEmpty(x.DefaultEndpoint))
            .WithName(L["ModelProviderDefaultEndpoint"]);
        RuleFor(t => t.ModelsEndpoint)
            .Must(x => Uri.TryCreate(x, UriKind.Absolute, out _))
            .When(x => !string.IsNullOrEmpty(x.ModelsEndpoint))
            .WithName(L["ModelProviderModelsEndpoint"]);
        RuleFor(t => t.Modalities).NotEmpty().WithName(L["ModelProviderModalities"]);
        RuleFor(t => t.ContextLength).GreaterThanOrEqualTo(0).LessThanOrEqualTo(2000000).WithName(L["ModelProviderContextLength"]);
        RuleForEach(t => t.Fields).ChildRules(
            f =>
            {
                f.RuleFor(x => x.Name).NotEmpty().WithName(L["Name"]);
                f.RuleFor(x => x.Type)
                    .Must(t => t is "string" or "int" or "double" or "bool" or "select")
                    .WithName(L["ModelProviderFieldType"]);
            }
        );
    }
}