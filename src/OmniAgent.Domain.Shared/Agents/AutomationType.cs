using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationType
{
    [Display(Description = $"Enum:{nameof(AutomationType)}.{nameof(Manual)}")]
    Manual = 0,

    [Display(Description = $"Enum:{nameof(AutomationType)}.{nameof(Scheduled)}")]
    Scheduled = 1,

    [Display(Description = $"Enum:{nameof(AutomationType)}.{nameof(EventTriggered)}")]
    EventTriggered = 2,

    [Display(Description = $"Enum:{nameof(AutomationType)}.{nameof(Api)}")]
    Api = 3,

    [Display(Description = $"Enum:{nameof(AutomationType)}.{nameof(FileWatcher)}")]
    FileWatcher = 4
}