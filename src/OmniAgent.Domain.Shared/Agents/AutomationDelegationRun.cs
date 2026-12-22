using System;

namespace OmniAgent.Agents;

public class AutomationDelegationRun
{
    public Guid AutomationId { get; set; }

    public string? TemplateKey { get; set; }

    public string? AutomationName { get; set; }

    public Guid RunId { get; set; }
}