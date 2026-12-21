using System;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Automations;
using Shouldly;
using Xunit;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public class AutomationsTabTests : AutomationComponentTestBase
{
    [Fact]
    public void Should_list_automations_targeting_the_agent()
    {
        var agentId = Guid.NewGuid();
        var service = Substitute.For<IAutomationAppService>();
        service.GetPagedListAsync(Arg.Any<AutomationListRequestDto>())
            .Returns(
                new AutomationPagedListDto(
                    [
                        new ManagedAutomationSummaryDto
                        {
                            Id = Guid.NewGuid(),
                            Name = "Nightly",
                            TargetAgents = [new AutomationTargetAgentDto { Id = agentId, Name = "Agent" }]
                        }
                    ],
                    1,
                    10,
                    0
                )
            );
        ((IServiceCollection) Services).AddSingleton(service);

        var cut = Render<AutomationsTab>(parameters => parameters.Add(x => x.Agent, new AgentUpsertDto { Id = agentId }));

        cut.WaitForState(() => cut.Markup.Contains("Nightly"));
        service.Received(1).GetPagedListAsync(Arg.Is<AutomationListRequestDto>(x => x.TargetAgentId == agentId));
    }
}