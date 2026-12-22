using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Services;
using Shouldly;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Blazor.Services;

public class AgentChatStreamBatcherTests
{
    private readonly IDistributedEventBus _eventBus = Substitute.For<IDistributedEventBus>();
    private readonly List<AgentChatEventEto> _events = [];
    private readonly AgentChatStreamBatcher _batcher;
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly string _sessionId = Guid.NewGuid().ToString();

    public AgentChatStreamBatcherTests()
    {
        _eventBus.PublishAsync(Arg.Do<AgentChatEventEto>(x => _events.Add(x))).Returns(Task.CompletedTask);
        _batcher = new AgentChatStreamBatcher(_eventBus);
    }

    [Fact]
    public async Task Chunks_within_the_interval_should_be_published_as_one_event_on_completion()
    {
        await _batcher.AppendAsync(_agentId, _sessionId, "Hel");
        await _batcher.AppendAsync(_agentId, _sessionId, "lo");
        await _batcher.AppendAsync(_agentId, _sessionId, "!");
        await _batcher.CompleteAsync(_agentId, _sessionId);

        _events.Select(x => x.Type).ShouldBe([AgentChatEventType.ChatStreamChunk, AgentChatEventType.ChatStreamEnd]);
        _events[0].Content.ShouldBe("Hello!");
        _events[1].Sequence.ShouldBe(_events[0].Sequence + 1);
    }

    [Fact]
    public async Task A_new_stream_should_continue_after_the_sequence_of_the_previous_one()
    {
        await _batcher.AppendAsync(_agentId, _sessionId, "first");
        await _batcher.CompleteAsync(_agentId, _sessionId);
        await _batcher.AppendAsync(_agentId, _sessionId, "second");
        await _batcher.CompleteAsync(_agentId, _sessionId);

        _events.Select(x => x.Content).ShouldBe(["first", null, "second", null]);
        _events.Select(x => x.Sequence).ShouldBeInOrder(SortDirection.Ascending);
        _events.Select(x => x.Sequence).ShouldBeUnique();
    }

    [Fact]
    public async Task A_chunk_after_the_interval_should_be_published_on_its_own()
    {
        var batcher = new FastFlushBatcher(_eventBus);

        await batcher.AppendAsync(_agentId, _sessionId, "a");
        await batcher.AppendAsync(_agentId, _sessionId, "b");
        await batcher.CompleteAsync(_agentId, _sessionId);

        _events.Select(x => x.Content).ShouldBe(["a", "b", null]);
        _events.Select(x => x.Sequence - _events[0].Sequence).ShouldBe([0, 1, 2]);
    }

    [Fact]
    public async Task Streams_of_different_agents_should_keep_their_own_sequence()
    {
        var otherAgentId = Guid.NewGuid();

        await _batcher.AppendAsync(_agentId, _sessionId, "one");
        await _batcher.AppendAsync(otherAgentId, _sessionId, "two");
        await _batcher.CompleteAsync(_agentId, _sessionId);
        await _batcher.CompleteAsync(otherAgentId, _sessionId);

        _events.Select(x => x.AgentId).ShouldBe([_agentId, _agentId, otherAgentId, otherAgentId]);
        _events[1].Sequence.ShouldBe(_events[0].Sequence + 1);
        _events[3].Sequence.ShouldBe(_events[2].Sequence + 1);
    }

    private sealed class FastFlushBatcher : AgentChatStreamBatcher
    {
        public FastFlushBatcher(IDistributedEventBus eventBus) : base(eventBus)
        {
        }

        protected override TimeSpan FlushInterval => TimeSpan.Zero;
    }
}