using System;
using System.Collections.Generic;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class TriggerManualAutomationRequestDto
{
    public Guid AutomationId { get; set; }

    public List<NameValueDto> Parameters { get; set; } = [];
}