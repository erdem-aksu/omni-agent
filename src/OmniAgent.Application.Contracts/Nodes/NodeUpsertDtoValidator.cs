using System;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Nodes;

public class NodeUpsertDtoValidator : FluentValidatorBase<NodeUpsertDto>
{
    public NodeUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().WithName(L["NodeName"]);
        RuleFor(t => t.Host)
            .NotEmpty()
            .Must(t => Uri.TryCreate(t, UriKind.Absolute, out _))
            .WithMessage(L["Validation:InvalidUrl"])
            .WithName(L["NodeHost"])
            .When(t => t.Kind == NodeKind.Docker);
        RuleFor(t => t.Host)
            .Must(DockerEndpointPolicy.IsAllowed)
            .WithMessage(L["NodeHostInsecure"])
            .When(t => t.Kind == NodeKind.Docker && Uri.TryCreate(t.Host, UriKind.Absolute, out _));
        RuleFor(t => t.Host)
            .Must(t => string.IsNullOrEmpty(t) || Uri.TryCreate(t, UriKind.Absolute, out _))
            .WithMessage(L["Validation:InvalidUrl"])
            .WithName(L["NodeHost"])
            .When(t => t.Kind == NodeKind.LocalWorker);
        RuleFor(t => t.Config).NotEmpty().When(t => t.Kind == NodeKind.Docker && !t.Id.HasValue && RequiresCertificate(t.Host)).WithName(L["NodeConfig"]);
        RuleFor(t => t.ApiEndpoint)
            .NotEmpty()
            .Must(t => Uri.TryCreate(t, UriKind.Absolute, out _))
            .WithMessage(L["Validation:InvalidUrl"])
            .WithName(L["NodeApiEndpoint"])
            .When(t => t.Kind == NodeKind.Docker);
        RuleFor(t => t.WebEndpoint)
            .Must(t => string.IsNullOrEmpty(t) || Uri.TryCreate(t, UriKind.Absolute, out _))
            .WithMessage(L["Validation:InvalidUrl"])
            .WithName(L["NodeWebEndpoint"]);
        RuleFor(t => t.DockerNetwork).MaximumLength(128).WithName(L["NodeDockerNetwork"]);
        RuleFor(t => t.ContainerImage).MaximumLength(256).WithName(L["NodeContainerImage"]);
        RuleFor(t => t.RegistryServerAddress).MaximumLength(256).WithName(L["NodeRegistryServerAddress"]);
        RuleFor(t => t.RegistryUsername).MaximumLength(256).WithName(L["NodeRegistryUsername"]);
        RuleFor(t => t.RegistryPassword).MaximumLength(256).WithName(L["NodeRegistryPassword"]);
        RuleFor(t => t.Tags).Must(NodeTags.AreValid).WithMessage(L["NodeTagsInvalid"]);
        RuleFor(t => t.MaxAgents).GreaterThanOrEqualTo(0).WithName(L["NodeMaxAgents"]);
    }

    private static bool RequiresCertificate(string? host) =>
        Uri.TryCreate(host, UriKind.Absolute, out var endpoint) && endpoint.Scheme == Uri.UriSchemeHttps;
}