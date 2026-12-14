using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AutomationUpdateForClientDto : EntityDto<Guid>
{
    public AutomationStatus? Status { get; set; }

    public DateTime? LastExecution { get; set; }

    public DateTime? NextExecution { get; set; }

    public int? RetryCount { get; set; }

    public List<AutomationStepUpdateForClientDto>? Steps { get; set; }
}