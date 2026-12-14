using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AutomationStepParameterDto : NameValueDto<string, string?>
{
    public bool IsTemplate { get; set; }

    public AutomationStepParameterDto()
    {
    }

    public AutomationStepParameterDto(string name, string value) : base(name, value)
    {
    }
}