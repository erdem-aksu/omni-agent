using System;
using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Chats;

public class CreateChatSessionDtoValidator : FluentValidatorBase<CreateChatSessionDto>
{
    public CreateChatSessionDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.AgentId).NotEmpty().WithName(L["Agent"]);
        RuleFor(t => t.Mode).IsInEnum();
        RuleFor(t => t.ParticipantAgentIds).Must(ids => ids == null || ids.All(id => id != Guid.Empty));
    }
}