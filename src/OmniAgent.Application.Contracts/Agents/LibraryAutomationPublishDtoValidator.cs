using FluentValidation;
using OmniAgent.Files;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class LibraryAutomationPublishDtoValidator : FluentValidatorBase<LibraryAutomationPublishDto>
{
    public LibraryAutomationPublishDtoValidator(IAbpLazyServiceProvider lazyServiceProvider)
        : base(lazyServiceProvider)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName(L["Name"]);
        RuleFor(x => x.Description).MaximumLength(500).WithName(L["Description"]);
        RuleFor(x => x.LongDescription).MaximumLength(5000).WithName(L["LongDescription"]);
        RuleFor(x => x.CustomCategoryName).MaximumLength(100).WithName(L["Category"]);
        RuleFor(x => x.ThumbnailFile).SetValidator(new ImageSaveDtoValidator(LazyServiceProvider)!).When(x => x.ThumbnailFile != null).WithName(L["ThumbnailFile"]);
    }
}