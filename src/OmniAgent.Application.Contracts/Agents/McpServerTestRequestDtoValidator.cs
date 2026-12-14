using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class McpServerTestRequestDtoValidator : FluentValidatorBase<McpServerTestRequestDto>
{
    public McpServerTestRequestDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(x => x.Server).NotNull().SetValidator(new AgentMcpServerUpsertDtoValidator(lazyServiceProvider));
    }
}