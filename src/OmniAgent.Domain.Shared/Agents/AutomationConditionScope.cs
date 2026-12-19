using System.Dynamic;

namespace OmniAgent.Agents;

public record AutomationConditionScope(
    ExpandoObject StepResults,
    ExpandoObject UserContext,
    ExpandoObject EventData,
    string? EventName,
    AutomationConditionSubject Automation,
    AutomationConditionSubject Agent)
{
    public static AutomationConditionScope Empty => new(new(), new(), new(), null, new(string.Empty, null), new(string.Empty, null));
}