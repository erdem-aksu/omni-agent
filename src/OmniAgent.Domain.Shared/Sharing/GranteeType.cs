using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Sharing;

public enum GranteeType
{
    [Display(Description = $"Enum:{nameof(GranteeType)}.{nameof(Role)}")]
    Role = 0,

    [Display(Description = $"Enum:{nameof(GranteeType)}.{nameof(User)}")]
    User = 1
}