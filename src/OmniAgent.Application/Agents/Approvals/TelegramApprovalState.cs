using System;
using System.Collections.Concurrent;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Approvals;

// Kept in memory only: after a restart Telegram redelivers unconfirmed updates, which the single decision rule absorbs.
public class TelegramApprovalState : ISingletonDependency
{
    private readonly ConcurrentDictionary<AnswerPromptKey, AnswerPrompt> _answerPrompts = new();

    private string? _token;
    private int _offset;

    public int GetOffset(string token) => token == _token ? _offset : 0;

    public void SetOffset(string token, int offset)
    {
        _token = token;
        _offset = offset;
    }

    public void AddAnswerPrompt(
        string token,
        long chatId,
        int messageId,
        string nonce,
        string approvalMessageId,
        long userId)
    {
        var now = DateTime.UtcNow;

        foreach (var (key, prompt) in _answerPrompts)
        {
            if (prompt.ExpiresAtUtc <= now)
            {
                _answerPrompts.TryRemove(key, out _);
            }
        }

        _answerPrompts[new AnswerPromptKey(token, chatId, messageId)] = new AnswerPrompt(
            nonce,
            approvalMessageId,
            userId,
            now.AddSeconds(ApprovalDecisionManager.MaxLifetimeSeconds)
        );
    }

    public AnswerPrompt? TakeAnswerPrompt(string token, long chatId, int messageId, long userId)
    {
        var key = new AnswerPromptKey(token, chatId, messageId);

        if (!_answerPrompts.TryGetValue(key, out var prompt) || prompt.UserId != userId)
        {
            return null;
        }

        return _answerPrompts.TryRemove(key, out prompt) && prompt.ExpiresAtUtc > DateTime.UtcNow
            ? prompt
            : null;
    }

    private readonly record struct AnswerPromptKey(string Token, long ChatId, int MessageId);

    public sealed record AnswerPrompt(string Nonce, string ApprovalMessageId, long UserId, DateTime ExpiresAtUtc);
}