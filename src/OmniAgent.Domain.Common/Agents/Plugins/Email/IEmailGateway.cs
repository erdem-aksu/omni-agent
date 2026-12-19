using System.Threading;
using System.Threading.Tasks;
using MimeKit;

namespace OmniAgent.Agents.Plugins.Email;

public interface IEmailGateway
{
    Task<IEmailMailbox> ConnectAsync(CancellationToken cancellationToken);

    Task SendAsync(MimeMessage message, CancellationToken cancellationToken);
}