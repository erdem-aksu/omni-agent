namespace OmniAgent.Agents.Execution;

public sealed record AutomationStepIteration(int Index, int Count, object? Item, string ItemText)
{
    public int Number => Index + 1;
}