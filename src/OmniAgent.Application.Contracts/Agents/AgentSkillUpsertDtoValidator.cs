using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentSkillUpsertDtoValidator : FluentValidatorBase<AgentSkillUpsertDto>
{
    public AgentSkillUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(AgentSkillLimits.MaxNameLength)
            .Must(name => name == null || !name.Any(char.IsControl))
            .WithMessage(L["Validation:InvalidName"])
            .WithName(L["Name"]);
        RuleFor(t => t.Description).MaximumLength(AgentSkillLimits.MaxDescriptionLength).WithName(L["Description"]);
        RuleFor(t => t.Instructions)
            .NotEmpty()
            .MaximumLength(AgentSkillLimits.MaxInstructionsLength)
            .Must(x => x == null || AgentSkillContent.IsText(x))
            .WithMessage(L["AgentSkillBinaryContent"])
            .WithName(L["Instructions"]);
        RuleFor(t => t.ExtraFrontmatter).MaximumLength(AgentSkillLimits.MaxExtraFrontmatterLength);
        RuleFor(t => t.Files)
            .Cascade(CascadeMode.Stop)
            .Must(x => x is not { Count: > AgentSkillLimits.MaxFiles })
            .WithMessage(L["Validation:ListCountExceedsLimit", AgentSkillLimits.MaxFiles])
            .Must(x => x == null || x.All(f => f != null && AgentSkillContent.IsValidPath(f.Path)))
            .WithMessage(L["AgentSkillInvalidFilePath"])
            .Must(x => x == null || !AgentSkillContent.HasPathConflict(x.Select(f => f.Path).ToList()))
            .WithMessage(L["AgentSkillInvalidFilePath"])
            .Must(x => x == null || x.All(f => f.Content != null && AgentSkillContent.IsText(f.Content)))
            .WithMessage(L["AgentSkillBinaryContent"])
            .Must(x => x == null || IsWithinSizeLimits(x))
            .WithMessage(L["AgentSkillTooLarge"]);
    }

    private static bool IsWithinSizeLimits(List<AgentSkillFileDto> files)
    {
        var total = 0L;

        foreach (var file in files)
        {
            var length = AgentSkillContent.GetLength(file.Content);
            total += length;

            if (length > AgentSkillLimits.MaxFileLength)
            {
                return false;
            }
        }

        return total <= AgentSkillLimits.MaxTotalFileLength;
    }
}
