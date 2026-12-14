using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public static class AutomationTypeIcons
{
    public static string Get(AutomationType type) => type switch
    {
        AutomationType.Scheduled => "schedule",
        AutomationType.EventTriggered => "bolt",
        AutomationType.Api => "webhook",
        AutomationType.FileWatcher => "folder_open",
        _ => "touch_app"
    };
}