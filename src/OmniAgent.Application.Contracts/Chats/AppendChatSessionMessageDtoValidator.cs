using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Chats;

public class AppendChatSessionMessageDtoValidator : FluentValidatorBase<AppendChatSessionMessageDto>
{
    public AppendChatSessionMessageDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.ChatSessionId).NotEmpty();
        RuleFor(t => t.Role).IsInEnum();
        RuleFor(t => t.ContentType).IsInEnum();
        RuleFor(t => t.Content).NotEmpty();
        RuleFor(t => t.FileName).MaximumLength(260);
    }
}