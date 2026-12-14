using System.ComponentModel.DataAnnotations;

namespace OmniAgent.EventLogs;

public enum EventLogEventLevel
{
    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Verbose)}")]
    Verbose,

    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Debug)}")]
    Debug,

    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Information)}")]
    Information,

    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Warning)}")]
    Warning,

    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Error)}")]
    Error,

    [Display(Description = $"Enum:{nameof(EventLogEventLevel)}.{nameof(Fatal)}")]
    Fatal
}