using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;

namespace OmniAgent.Clock;

public enum DateTimeExpressionUnit
{
    [EnumMember(Value = "s")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Second)}")]
    Second,

    [EnumMember(Value = "m")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Minute)}")]
    Minute,

    [EnumMember(Value = "h")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Hour)}")]
    Hour,

    [EnumMember(Value = "d")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Day)}")]
    Day,

    [EnumMember(Value = "w")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Week)}")]
    Week,

    [EnumMember(Value = "M")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Month)}")]
    Month,

    [EnumMember(Value = "y")]
    [Display(Description = $"Enum:{nameof(DateTimeExpressionUnit)}.{nameof(Year)}")]
    Year
}