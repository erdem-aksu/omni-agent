using System;
using System.Globalization;
using System.Threading.Tasks;
using OmniAgent.BackgroundJobs;
using OmniAgent.Emailing.Models;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace OmniAgent.Emailing;

public class WorkflowEmailer : IWorkflowEmailer, ITransientDependency
{
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly IdentityUserManager _userManager;

    public WorkflowEmailer(IHangfireJobManager hangfireJobManager, IdentityUserManager userManager)
    {
        _hangfireJobManager = hangfireJobManager;
        _userManager = userManager;
    }

    public async Task SendPasswordResetAsync(IdentityUser user, string url)
    {
        await _hangfireJobManager.EnqueueAsync<IEmailSendJob>(
            new EmailSendJobArgs
            {
                TemplateName = OmniAgentEmailTemplates.Account.PasswordReset,
                Model = new PasswordResetEmailModel
                {
                    Name = user.Name,
                    Url = url
                },
                ToAddress = user.Email,
                ToName = user.Name,
                UserId = user.Id,
                Culture = CultureInfo.CurrentCulture.Name
            }
        );
    }

    public async Task SendEmailConfirmationAsync(IdentityUser user, string url)
    {
        await _hangfireJobManager.EnqueueAsync<IEmailSendJob>(
            new EmailSendJobArgs
            {
                TemplateName = OmniAgentEmailTemplates.Account.EmailConfirmation,
                Model = new EmailConfirmationEmailModel
                {
                    Name = user.Name,
                    Url = url
                },
                ToAddress = user.Email,
                ToName = user.Name,
                UserId = user.Id,
                Culture = CultureInfo.CurrentCulture.Name
            }
        );
    }

    public async Task SendNodeOfflineAsync(string nodeName, DateTime lastHeartbeatAtUtc)
    {
        foreach (var user in await _userManager.GetUsersInRoleAsync("admin"))
        {
            await _hangfireJobManager.EnqueueAsync<IEmailSendJob>(
                new EmailSendJobArgs
                {
                    TemplateName = OmniAgentEmailTemplates.Nodes.Offline,
                    Model = new NodeOfflineEmailModel
                    {
                        NodeName = nodeName,
                        LastHeartbeatAtUtc = lastHeartbeatAtUtc
                    },
                    ToAddress = user.Email,
                    ToName = user.Name ?? user.UserName,
                    UserId = user.Id
                }
            );
        }
    }

    public async Task SendAutomationPausedAsync(Guid userId, string automationName, int failureCount)
    {
        var user = await _userManager.GetByIdAsync(userId);

        await _hangfireJobManager.EnqueueAsync<IEmailSendJob>(
            new EmailSendJobArgs
            {
                TemplateName = OmniAgentEmailTemplates.Automations.Paused,
                Model = new AutomationPausedEmailModel
                {
                    AutomationName = automationName,
                    FailureCount = failureCount
                },
                ToAddress = user.Email,
                ToName = user.Name ?? user.UserName,
                UserId = user.Id
            }
        );
    }
}