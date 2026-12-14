using System;
using System.IO;
using System.Linq;
using FluentValidation;
using Humanizer;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentKnowledgeUpsertDtoValidator : FluentValidatorBase<AgentKnowledgeUpsertDto>
{
    public AgentKnowledgeUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Title).NotEmpty().WithName(L["Title"]);
        RuleFor(t => t.Content).MaximumLength(65536).WithName(L["Content"]);
        RuleFor(t => t.File)
            .NotEmpty()
            .Must((_, v, _) => v?.Length <= 5 * 1024 * 1024)
            .WithMessage(L["FileLengthExceeded", (5 * 1024 * 1024).Bytes().Humanize()])
            .When(x => string.IsNullOrWhiteSpace(x.Content) && !x.Id.HasValue)
            .WithName(L["File"]);
        RuleFor(x => x.FileName)
            .NotEmpty()
            .Must(
                (_, v, _) =>
                {
                    var extension = Path.GetExtension(v);

                    if (string.IsNullOrEmpty(extension))
                    {
                        return false;
                    }

                    return new[] { ".txt", ".pdf", ".docx", ".md" }.Any(x => x.Equals(extension, StringComparison.OrdinalIgnoreCase));
                }
            )
            .WithMessage(L["Validation:InvalidFileExtension"])
            .When(x => string.IsNullOrWhiteSpace(x.Content) && !x.Id.HasValue)
            .WithName(L["File"]);
    }
}