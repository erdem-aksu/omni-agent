using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

public class AutomationRunEventHandler : IDistributedEventHandler<AutomationRunCancelEventData>, ITransientDependency
{
    private IAutomationRunCanceller AutomationRunCanceller { get; }

    public AutomationRunEventHandler(IAutomationRunCanceller automationRunCanceller)
    {
        AutomationRunCanceller = automationRunCanceller;
    }

    public Task HandleEventAsync(AutomationRunCancelEventData eventData) =>
        AutomationRunCanceller.CancelRunAsync(eventData.AutomationRunId);
}