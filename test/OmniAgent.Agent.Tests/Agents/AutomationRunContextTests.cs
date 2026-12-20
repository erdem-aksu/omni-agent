using System;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunContextTests
{
    [Fact]
    public void Side_effect_should_be_marked_on_the_parent_scopes()
    {
        using var outer = AutomationRunContext.Begin(Guid.NewGuid());
        using var inner = AutomationRunContext.Begin(Guid.NewGuid());

        AutomationRunContext.MarkSideEffect();

        inner.SideEffectOccurred.ShouldBeTrue();
        outer.SideEffectOccurred.ShouldBeTrue();
    }

    [Fact]
    public void Replayable_side_effect_should_not_mark_a_parent_automation()
    {
        using var parent = AutomationRunContext.Begin(Guid.NewGuid());
        using var child = AutomationRunContext.Begin(Guid.NewGuid());

        AutomationRunContext.MarkSideEffect();
        AutomationRunContext.MarkSideEffectReplayable();

        child.SideEffectsReplayable.ShouldBeTrue();
        parent.SideEffectOccurred.ShouldBeTrue();
        parent.SideEffectsReplayable.ShouldBeFalse();
    }

    [Fact]
    public void An_unreplayable_side_effect_should_keep_the_scope_unreplayable()
    {
        using var scope = AutomationRunContext.Begin(Guid.NewGuid());

        AutomationRunContext.MarkSideEffectReplayable();
        AutomationRunContext.MarkSideEffect();
        AutomationRunContext.MarkSideEffect();

        scope.SideEffectsReplayable.ShouldBeFalse();
    }
}