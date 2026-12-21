using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using Shouldly;
using Volo.Abp.ObjectMapping;
using Xunit;

namespace OmniAgent.Recipes;

public class LibraryAutomationMappingTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private IObjectMapper ObjectMapper => ServiceProvider.GetRequiredService<IObjectMapper>();

    [Fact]
    public void A_library_entry_should_map_to_an_automation_dto_with_its_steps()
    {
        var entry = new LibraryAutomationEntry
        {
            Name = "Nightly",
            Description = "Runs.",
            Type = AutomationType.Scheduled,
            Cron = "0 0 * * *",
            Steps =
            [
                new LibraryAutomationEntryStep { Order = 1, Name = "First", Action = "Local-Echo" },
                new LibraryAutomationEntryStep { Order = 2, Name = "Second", Action = "Local-Echo" }
            ]
        };

        var automation = ObjectMapper.Map<LibraryAutomationEntry, Automation>(entry);
        var dto = ObjectMapper.Map<Automation, AutomationDto>(automation);

        dto.Name.ShouldBe("Nightly");
        dto.Type.ShouldBe(AutomationType.Scheduled);
        dto.Cron.ShouldBe("0 0 * * *");
        dto.Steps.Select(x => x.Name).ShouldBe(["First", "Second"]);
    }
}