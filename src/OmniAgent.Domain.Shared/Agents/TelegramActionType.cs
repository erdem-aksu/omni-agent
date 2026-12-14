using System;
using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

[Flags]
public enum TelegramActionType
{
    [Display(Description = $"Enum:{nameof(TelegramActionType)}.{nameof(Ban)}")]
    Ban = 1,

    [Display(Description = $"Enum:{nameof(TelegramActionType)}.{nameof(Mute)}")]
    Mute = 2,

    [Display(Description = $"Enum:{nameof(TelegramActionType)}.{nameof(Kick)}")]
    Kick = 4,

    [Display(Description = $"Enum:{nameof(TelegramActionType)}.{nameof(DeleteMessage)}")]
    DeleteMessage = 8,

    [Display(Description = $"Enum:{nameof(TelegramActionType)}.{nameof(Warn)}")]
    Warn = 16
}