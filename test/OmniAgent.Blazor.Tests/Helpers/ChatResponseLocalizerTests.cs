using Microsoft.Extensions.Localization;
using NSubstitute;
using Shouldly;
using Xunit;

namespace OmniAgent.Blazor.Helpers;

public class ChatResponseLocalizerTests
{
    [Fact]
    public void A_failed_run_key_should_be_localized()
    {
        var localizer = Substitute.For<IStringLocalizer>();
        localizer["ChatRunStartFailed"].Returns(new LocalizedString("ChatRunStartFailed", "Your message could not be processed."));

        ChatResponseLocalizer.Localize("ChatRunStartFailed", localizer)
            .ShouldBe("Your message could not be processed.");
    }

    [Fact]
    public void An_agent_answer_should_be_kept_as_it_is()
    {
        var localizer = Substitute.For<IStringLocalizer>();

        ChatResponseLocalizer.Localize("Hello", localizer).ShouldBe("Hello");
    }
}