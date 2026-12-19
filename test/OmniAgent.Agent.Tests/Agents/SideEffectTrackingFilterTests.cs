using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class SideEffectTrackingFilterTests
{
    [Fact]
    public async Task Completed_tool_with_side_effects_should_mark_the_running_automation_and_its_parents()
    {
        using var outer = AutomationRunContext.Begin(Guid.NewGuid());
        using var inner = AutomationRunContext.Begin(Guid.NewGuid());

        await InvokeAsync(hasSideEffects: true);

        inner.SideEffectOccurred.ShouldBeTrue();
        outer.SideEffectOccurred.ShouldBeTrue();
    }

    [Fact]
    public async Task Read_only_tool_should_not_mark_anything()
    {
        using var scope = AutomationRunContext.Begin(Guid.NewGuid());

        await InvokeAsync(hasSideEffects: false);

        scope.SideEffectOccurred.ShouldBeFalse();
    }

    [Fact]
    public async Task Failed_tool_should_not_mark_anything()
    {
        using var scope = AutomationRunContext.Begin(Guid.NewGuid());

        await Should.ThrowAsync<InvalidOperationException>(() => InvokeAsync(hasSideEffects: true, fail: true));

        scope.SideEffectOccurred.ShouldBeFalse();
    }

    [Fact]
    public async Task Tool_outside_an_automation_run_should_not_throw()
    {
        await Should.NotThrowAsync(() => InvokeAsync(hasSideEffects: true));

        AutomationRunContext.CurrentAutomationId.ShouldBeNull();
    }

    [Fact]
    public async Task Side_effect_should_not_leak_into_a_sibling_scope_that_ended()
    {
        var first = AutomationRunContext.Begin(Guid.NewGuid());
        first.Dispose();

        using var second = AutomationRunContext.Begin(Guid.NewGuid());

        await InvokeAsync(hasSideEffects: true);

        second.SideEffectOccurred.ShouldBeTrue();
        first.SideEffectOccurred.ShouldBeFalse();
    }

    private static async Task InvokeAsync(bool hasSideEffects, bool fail = false)
    {
        var kernel = new Kernel();
        kernel.FunctionInvocationFilters.Add(new SideEffectTrackingFilter());
        var function = KernelFunctionFactory.CreateFromMethod(
            () => fail ? throw new InvalidOperationException("boom") : "ok",
            new KernelFunctionFromMethodOptions
            {
                FunctionName = "Run",
                AdditionalMetadata = new ReadOnlyDictionary<string, object?>(
                    new Dictionary<string, object?> { [HasSideEffectsAttribute.MetadataKey] = hasSideEffects }
                )
            }
        );

        await function.InvokeAsync(kernel);
    }
}