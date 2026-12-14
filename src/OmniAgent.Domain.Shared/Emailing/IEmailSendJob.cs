using OmniAgent.BackgroundJobs;

namespace OmniAgent.Emailing;

public interface IEmailSendJob : IAsyncBackgroundJob<EmailSendJobArgs>;