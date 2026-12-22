using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationRunStarter
{
    Task<AutomationRun?> StartAsync(AutomationRunStartInput input);

    Task<AutomationRunStartResult> TryStartAsync(AutomationRunStartInput input);

    /// <summary>
    /// Starts the runs of many inputs with one agent lookup and one insert. The results are in input
    /// order and a failing input does not affect the others.
    /// </summary>
    Task<List<AutomationRunStartResult>> TryStartManyAsync(IReadOnlyList<AutomationRunStartInput> inputs);

    Task<AutomationRun?> StartChatAsync(ChatRunStartInput input);
}