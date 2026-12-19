using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins.Email;

public class EmailInboxPoller
{
    public const int BatchSize = 20;

    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(15);

    private readonly IEmailGateway _gateway;
    private readonly EmailCursorStore _cursorStore;
    private readonly string _cursorKey;
    private readonly string _folder;
    private readonly bool _unreadOnly;
    private readonly TimeSpan _interval;
    private readonly Action<Exception>? _onError;

    public EmailInboxPoller(
        IEmailGateway gateway,
        EmailCursorStore cursorStore,
        string cursorKey,
        string folder,
        bool unreadOnly,
        TimeSpan interval,
        Action<Exception>? onError = null)
    {
        _gateway = gateway;
        _cursorStore = cursorStore;
        _cursorKey = cursorKey;
        _folder = folder;
        _unreadOnly = unreadOnly;
        _interval = interval;
        _onError = onError;
    }

    public static TimeSpan GetDelay(TimeSpan interval, int consecutiveFailures) =>
        consecutiveFailures <= 0
            ? interval
            : TimeSpan.FromTicks(Math.Min(interval.Ticks << Math.Min(consecutiveFailures, 6), MaxBackoff.Ticks));

    public async Task RunAsync(Func<EmailMessageData, Task> publish, CancellationToken cancellationToken)
    {
        var failures = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await PollOnceAsync(publish, cancellationToken);
                failures = 0;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                failures++;
                _onError?.Invoke(ex);
            }

            try
            {
                await Task.Delay(GetDelay(_interval, failures), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public async Task<int> PollOnceAsync(Func<EmailMessageData, Task> publish, CancellationToken cancellationToken)
    {
        await using var mailbox = await _gateway.ConnectAsync(cancellationToken);

        var info = await mailbox.OpenAsync(_folder, cancellationToken);
        var cursor = _cursorStore.Load(_cursorKey);

        if (cursor == null || cursor.UidValidity != info.UidValidity)
        {
            _cursorStore.Save(_cursorKey, new EmailCursor(info.UidValidity, info.NextUid - 1));

            return 0;
        }

        var messages = (await mailbox.FetchAfterAsync(cursor.LastUid, _unreadOnly, BatchSize, cancellationToken))
            .Where(x => x.Uid > cursor.LastUid)
            .OrderBy(x => x.Uid)
            .ToList();

        foreach (var message in messages)
        {
            await publish(message);
            _cursorStore.Save(_cursorKey, new EmailCursor(info.UidValidity, message.Uid));
        }

        return messages.Count;
    }
}