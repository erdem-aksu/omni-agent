using System;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class GetMcpAuthUrlRequestDtoValidator : FluentValidatorBase<GetMcpAuthUrlRequestDto>
{
    public GetMcpAuthUrlRequestDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(x => x.Endpoint).NotEmpty().Must(x => Uri.IsWellFormedUriString(x, UriKind.Absolute)).WithName(L["Endpoint"]);
    }
}