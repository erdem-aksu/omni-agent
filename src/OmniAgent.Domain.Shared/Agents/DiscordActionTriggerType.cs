using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum DiscordActionTriggerType
{
    [Display(Description = $"Enum:{nameof(DiscordActionTriggerType)}.{nameof(Command)}")]
    Command = 0,

    [Display(Description = $"Enum:{nameof(DiscordActionTriggerType)}.{nameof(Auto)}")]
    Auto = 1
}