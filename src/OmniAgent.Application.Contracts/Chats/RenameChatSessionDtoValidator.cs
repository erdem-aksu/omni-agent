using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Chats;

public class RenameChatSessionDtoValidator : FluentValidatorBase<RenameChatSessionDto>
{
    public RenameChatSessionDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Title).NotEmpty().MaximumLength(200).WithName(L["Title"]);
    }
}