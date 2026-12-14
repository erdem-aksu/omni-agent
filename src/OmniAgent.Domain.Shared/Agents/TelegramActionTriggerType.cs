using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum TelegramActionTriggerType
{
    [Display(Description = $"Enum:{nameof(TelegramActionTriggerType)}.{nameof(Command)}")]
    Command = 0,

    [Display(Description = $"Enum:{nameof(TelegramActionTriggerType)}.{nameof(Auto)}")]
    Auto = 1
}