using System.Collections.Generic;

namespace OmniAgent.Agents;

public class LibraryAutomationEntryStepDto
{
    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Action { get; set; }

    public List<AutomationStepParameterDto> Parameters { get; set; } = [];

    public List<int> Dependencies { get; set; } = [];

    public AutomationStepExecutionType ExecutionType { get; set; } = AutomationStepExecutionType.Direct;

    public string? ForEachItems { get; set; }

    public string? Condition { get; set; }

    public bool IsConditionAIAssisted { get; set; }
}