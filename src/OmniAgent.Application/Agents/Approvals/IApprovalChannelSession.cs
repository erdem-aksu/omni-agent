using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Approvals;

public interface IApprovalChannelSession
{
    /// <summary>
    /// Returns the channel's id of the sent message.
    /// </summary>
    Task<string> SendAsync(ApprovalChannelMessage message, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApprovalChannelResponse>> ReceiveAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Shows the outcome to the responder. Refused covers every refusal that is not about a missing answer, so a stranger learns nothing about the request.
    /// </summary>
    Task AnswerAsync(ApprovalChannelResponse response, ApprovalChannelOutcome outcome, CancellationToken cancellationToken);
}