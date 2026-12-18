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
    /// A null decision means the response was refused.
    /// </summary>
    Task AnswerAsync(ApprovalChannelResponse response, bool? decision, CancellationToken cancellationToken);
}