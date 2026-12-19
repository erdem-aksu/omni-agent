using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins.Email;

public interface IEmailMailbox : IAsyncDisposable
{
    Task<EmailFolderInfo> OpenAsync(string folder, CancellationToken cancellationToken);

    Task<List<EmailMessageData>> FetchAfterAsync(
        uint lastUid,
        bool unreadOnly,
        int limit,
        CancellationToken cancellationToken);

    Task<EmailMessageData?> GetAsync(uint uid, CancellationToken cancellationToken);

    Task<List<EmailMessageData>> ListRecentAsync(
        int count,
        bool unreadOnly,
        CancellationToken cancellationToken);
}