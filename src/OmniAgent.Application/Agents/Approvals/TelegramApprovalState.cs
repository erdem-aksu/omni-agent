using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Approvals;

// Kept in memory only: after a restart Telegram redelivers unconfirmed updates, which the single decision rule absorbs.
public class TelegramApprovalState : ISingletonDependency
{
    private string? _token;
    private int _offset;

    public int GetOffset(string token) => token == _token ? _offset : 0;

    public void SetOffset(string token, int offset)
    {
        _token = token;
        _offset = offset;
    }
}