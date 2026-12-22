using Volo.Abp;

namespace OmniAgent.Agents;

public class AutomationStepParameter : NameValue<string?>
{
    public bool IsTemplate { get; set; }
}