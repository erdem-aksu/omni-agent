using System;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentMcpServerUpsertDtoValidator : FluentValidatorBase<AgentMcpServerUpsertDto>
{
    public AgentMcpServerUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().Matches("^[a-zA-Z]+$").WithName(L["Name"]);
        RuleFor(t => t.Endpoint).NotEmpty().WithName(L["Endpoint"]);
        RuleFor(t => t.Endpoint)
            .Must(x => Uri.TryCreate(x, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            .When(t => t.TransportType == AgentMcpTransportType.Http)
            .WithMessage(L["Validation:InvalidUrl"])
            .WithName(L["Endpoint"]);
        RuleFor(x => x.TransportType).IsInEnum().WithName(L["TransportType"]);
        RuleFor(t => t.Headers)
            .Must(m => m is not { Count: > 20 })
            .WithMessage(L["Validation:ListCountExceedsLimit", 20])
            .WithName(L["Headers"])
            .ForEach(
                x => x.ChildRules(
                    r =>
                    {
                        r.RuleFor(p => p.Name).NotEmpty().MaximumLength(200).WithName(L["HeaderName"]);
                        r.RuleFor(p => p.Value).NotEmpty().MaximumLength(2000).WithName(L["HeaderValue"]);
                    }
                )
            );
    }
}