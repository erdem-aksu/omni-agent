using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationRunStarter
{
    Task<AutomationRun?> StartAsync(AutomationRunStartInput input);

    Task<AutomationRunStartResult> TryStartAsync(AutomationRunStartInput input);

    Task<AutomationRun?> StartChatAsync(ChatRunStartInput input);
}