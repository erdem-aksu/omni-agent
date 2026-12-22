using System;
using System.Threading.Tasks;
using Volo.Abp.Identity;

namespace OmniAgent.Emailing;

public interface IWorkflowEmailer
{
    Task SendPasswordResetAsync(IdentityUser user, string url);

    Task SendEmailConfirmationAsync(IdentityUser user, string url);

    Task SendNodeOfflineAsync(string nodeName, DateTime lastHeartbeatAtUtc);

    Task SendAutomationPausedAsync(Guid userId, string automationName, int failureCount);
}
