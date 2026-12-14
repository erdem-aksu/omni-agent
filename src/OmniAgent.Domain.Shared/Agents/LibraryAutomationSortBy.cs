using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum LibraryAutomationSortBy
{
    [Display(Description = $"Enum:{nameof(LibraryAutomationSortBy)}.{nameof(Newest)}")]
    Newest = 0,

    [Display(Description = $"Enum:{nameof(LibraryAutomationSortBy)}.{nameof(Popular)}")]
    Popular = 1,

    [Display(Description = $"Enum:{nameof(LibraryAutomationSortBy)}.{nameof(Featured)}")]
    Featured = 2
}