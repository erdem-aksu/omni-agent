using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum LibraryAutomationStatus
{
    [Display(Description = $"Enum:{nameof(LibraryAutomationStatus)}.{nameof(Draft)}")]
    Draft = 0,

    [Display(Description = $"Enum:{nameof(LibraryAutomationStatus)}.{nameof(Published)}")]
    Published = 1,

    [Display(Description = $"Enum:{nameof(LibraryAutomationStatus)}.{nameof(Archived)}")]
    Archived = 2
}