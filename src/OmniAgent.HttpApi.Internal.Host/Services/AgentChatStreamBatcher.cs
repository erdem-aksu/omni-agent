using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading.Tasks;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

/// <summary>
/// Collects the streamed chat chunks of an agent and publishes them in small batches, so a token stream does not
/// become one event bus message per token. A chunk call publishes the batch itself when the interval elapsed, so no
/// timer is needed and the order of the chunks is kept. Every stream event carries its position in the stream.
/// </summary>
public class AgentChatStreamBatcher : ISingletonDependency
{
    private readonly ConcurrentDictionary<string, StreamBuffer> _buffers = new();
    private readonly IDistributedEventBus _eventBus;

    public AgentChatStreamBatcher(IDistributedEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    protected virtual TimeSpan FlushInterval => TimeSpan.FromMilliseconds(75);

    public async Task AppendAsync(Guid agentId, string sessionId, string chunk)
    {
        var buffer = _buffers.GetOrAdd(GetKey(agentId, sessionId), _ => new StreamBuffer { LastFlush = DateTime.UtcNow });

        string content;
        long sequence;

        lock (buffer)
        {
            buffer.Content.Append(chunk);

            if (DateTime.UtcNow - buffer.LastFlush < FlushInterval)
            {
                return;
            }

            (content, sequence) = Take(buffer);
        }

        await PublishAsync(AgentChatEventType.ChatStreamChunk, agentId, sessionId, content, sequence);
    }

    public async Task CompleteAsync(Guid agentId, string sessionId)
    {
        if (!_buffers.TryRemove(GetKey(agentId, sessionId), out var buffer))
        {
            await PublishAsync(AgentChatEventType.ChatStreamEnd, agentId, sessionId, null, 0);

            return;
        }

        string content;
        long sequence;
        long endSequence;

        lock (buffer)
        {
            content = buffer.Content.ToString();
            buffer.Content.Clear();

            sequence = content.Length > 0 ? ++buffer.Sequence : 0;
            endSequence = buffer.Sequence + 1;
        }

        if (sequence > 0)
        {
            await PublishAsync(AgentChatEventType.ChatStreamChunk, agentId, sessionId, content, sequence);
        }

        await PublishAsync(AgentChatEventType.ChatStreamEnd, agentId, sessionId, null, endSequence);
    }

    private static (string Content, long Sequence) Take(StreamBuffer buffer)
    {
        var content = buffer.Content.ToString();
        buffer.Content.Clear();
        buffer.LastFlush = DateTime.UtcNow;
        buffer.Sequence++;

        return (content, buffer.Sequence);
    }

    private Task PublishAsync(AgentChatEventType type, Guid agentId, string sessionId, string? content, long sequence) =>
        _eventBus.PublishAsync(
            new AgentChatEventEto
            {
                Type = type,
                AgentId = agentId,
                SessionId = sessionId,
                Content = content,
                Sequence = sequence
            }
        );

    private static string GetKey(Guid agentId, string sessionId) => $"{sessionId}:{agentId:N}";

    private sealed class StreamBuffer
    {
        public StringBuilder Content { get; } = new();

        // Starts at the clock, so a new stream continues after the previous one instead of looking redelivered.
        public long Sequence { get; set; } = DateTime.UtcNow.Ticks;

        public DateTime LastFlush { get; set; }
    }
}