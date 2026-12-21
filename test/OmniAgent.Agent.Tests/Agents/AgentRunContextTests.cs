using System;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentRunContextTests
{
    [Fact]
    public void Side_effect_should_be_marked_on_the_parent_scopes()
    {
        using var outer = AgentRunContext.Begin(Guid.NewGuid());
        using var inner = AgentRunContext.Begin(Guid.NewGuid());

        AgentRunContext.MarkSideEffect();

        inner.SideEffectOccurred.ShouldBeTrue();
        outer.SideEffectOccurred.ShouldBeTrue();
    }

    [Fact]
    public void Replayable_side_effect_should_not_mark_a_parent_automation()
    {
        using var parent = AgentRunContext.Begin(Guid.NewGuid());
        using var child = AgentRunContext.Begin(Guid.NewGuid());

        AgentRunContext.MarkSideEffect();
        AgentRunContext.MarkSideEffectReplayable();

        child.SideEffectsReplayable.ShouldBeTrue();
        parent.SideEffectOccurred.ShouldBeTrue();
        parent.SideEffectsReplayable.ShouldBeFalse();
    }

    [Fact]
    public void An_unreplayable_side_effect_should_keep_the_scope_unreplayable()
    {
        using var scope = AgentRunContext.Begin(Guid.NewGuid());

        AgentRunContext.MarkSideEffectReplayable();
        AgentRunContext.MarkSideEffect();
        AgentRunContext.MarkSideEffect();

        scope.SideEffectsReplayable.ShouldBeFalse();
    }
}