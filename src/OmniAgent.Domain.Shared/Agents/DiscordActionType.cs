using System;
using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

[Flags]
public enum DiscordActionType
{
    [Display(Description = $"Enum:{nameof(DiscordActionType)}.{nameof(Ban)}")]
    Ban = 1,

    [Display(Description = $"Enum:{nameof(DiscordActionType)}.{nameof(Mute)}")]
    Mute = 2,

    [Display(Description = $"Enum:{nameof(DiscordActionType)}.{nameof(Kick)}")]
    Kick = 4,

    [Display(Description = $"Enum:{nameof(DiscordActionType)}.{nameof(DeleteMessage)}")]
    DeleteMessage = 8,

    [Display(Description = $"Enum:{nameof(DiscordActionType)}.{nameof(Warn)}")]
    Warn = 16
}