using System.Collections.Generic;
using System.Text.Json;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ChatActivityReporterTests
{
    [Fact]
    public void Summary_should_keep_every_field_when_one_value_is_huge()
    {
        var arguments = new KernelArguments
        {
            ["prompt"] = new string('x', 100000),
            ["additionalArguments"] = "--flag",
            ["workingDirectory"] = "C:\\work"
        };

        var summary = ChatActivityReporter.SummarizeArguments(arguments, 1000);

        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(summary)!;
        parsed.Keys.ShouldBe(["prompt", "additionalArguments", "workingDirectory"], ignoreOrder: true);
        parsed["additionalArguments"].ShouldBe("--flag");
        parsed["workingDirectory"].ShouldBe("C:\\work");
        parsed["prompt"].ShouldContain("(+");
        summary.Length.ShouldBeLessThan(1300);
    }

    [Fact]
    public void Summary_should_not_touch_values_that_fit()
    {
        var arguments = new KernelArguments { ["a"] = "1", ["b"] = null };

        ChatActivityReporter.SummarizeArguments(arguments, 1000).ShouldBe("{\"a\":\"1\",\"b\":null}");
    }

    [Fact]
    public void Several_long_values_should_share_the_budget()
    {
        var arguments = new KernelArguments { ["a"] = new string('x', 5000), ["b"] = new string('y', 5000) };

        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(ChatActivityReporter.SummarizeArguments(arguments, 1000))!;

        parsed["a"].ShouldStartWith("xxx");
        parsed["b"].ShouldStartWith("yyy");
    }

    [Fact]
    public void Empty_arguments_should_give_an_empty_summary() =>
        ChatActivityReporter.SummarizeArguments(null, 100).ShouldBeEmpty();
}