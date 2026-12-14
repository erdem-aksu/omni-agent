using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.SemanticKernel.ChatCompletion;
using OmniAgent.Agents;
using Shouldly;
using Xunit;

namespace OmniAgent.Chats;

public class ChatStabilityTests
{
    [Fact]
    public async Task Should_Block_Localhost_Without_Allowlist()
    {
        var exception = await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync("http://localhost:8317/v1/chat/completions")
        );

        exception.Message.ShouldContain("localhost");
    }

    [Fact]
    public async Task Should_Allow_Localhost_When_HostPort_Allowlisted()
    {
        await HttpSecurityValidator.ValidateUrlAsync(
            "http://localhost:8317/v1/chat/completions",
            ["localhost:8317"]
        );
    }

    [Fact]
    public async Task Should_Allow_Localhost_On_Any_Port_When_Host_Allowlisted()
    {
        await HttpSecurityValidator.ValidateUrlAsync(
            "http://localhost:9999/v1/chat/completions",
            ["localhost"]
        );
    }

    [Fact]
    public async Task Should_Block_Localhost_On_Other_Port_When_Only_Specific_Port_Allowed()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync(
                "http://localhost:9999/v1/chat/completions",
                ["localhost:8317"]
            )
        );
    }

    [Fact]
    public async Task Should_Block_Private_Ip()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync("http://192.168.1.10/v1")
        );
    }

    [Fact]
    public async Task Should_Block_Ipv4Mapped_Private_Ip()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync("http://[::ffff:192.168.1.10]/v1")
        );
    }

    [Fact]
    public async Task Should_Block_Cgnat_Ip()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync("http://100.64.1.10/v1")
        );
    }

    [Fact]
    public async Task Should_Allow_Public_Ip()
    {
        await HttpSecurityValidator.ValidateUrlAsync("https://93.184.215.14/v1");
    }

    [Fact]
    public async Task Should_Block_Non_Http_Scheme()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => HttpSecurityValidator.ValidateUrlAsync("ftp://example.com/resource")
        );
    }

    [Fact]
    public void Should_Estimate_Tokens_By_Quarter_Chars()
    {
        ModelContextBudget.EstimateTokens(null).ShouldBe(0);
        ModelContextBudget.EstimateTokens(string.Empty).ShouldBe(0);
        ModelContextBudget.EstimateTokens("abcd").ShouldBe(1);
        ModelContextBudget.EstimateTokens("abcde").ShouldBe(2);
    }

    [Fact]
    public void Should_Use_MaxInputTokens_When_No_ContextLength()
    {
        var config = new AgentModelConfigDto { MaxInputTokens = 32000 };

        ModelContextBudget.GetEffectiveInputBudget(config).ShouldBe(32000);
    }

    [Fact]
    public void Should_Cap_Budget_By_ContextLength_Minus_Output_And_Margin()
    {
        var config = new AgentModelConfigDto
        {
            MaxInputTokens = 0,
            MaxOutputTokens = 2000,
            ProviderContextLength = 128000
        };

        ModelContextBudget.GetEffectiveInputBudget(config).ShouldBe(128000 - 2000 - 6400);
    }

    [Fact]
    public void Should_Take_Min_Of_MaxInputTokens_And_Context_Budget()
    {
        var config = new AgentModelConfigDto
        {
            MaxInputTokens = 10000,
            MaxOutputTokens = 2000,
            ProviderContextLength = 128000
        };

        ModelContextBudget.GetEffectiveInputBudget(config).ShouldBe(10000);
    }

    [Fact]
    public void Should_Be_Unbounded_When_Nothing_Is_Set()
    {
        var config = new AgentModelConfigDto { MaxInputTokens = 0 };

        ModelContextBudget.GetEffectiveInputBudget(config).ShouldBe(int.MaxValue);
    }

    [Fact]
    public void Should_Floor_Budget_At_1024()
    {
        var config = new AgentModelConfigDto
        {
            MaxInputTokens = 0,
            MaxOutputTokens = 5000,
            ProviderContextLength = 1000
        };

        ModelContextBudget.GetEffectiveInputBudget(config).ShouldBe(1024);
    }

    [Fact]
    public void Should_Keep_Newest_History_That_Fits_Budget_In_Order()
    {
        var history = new List<string> { "a000", "a001", "a002", "a003", "a004" };

        var trimmed = ModelContextBudget.TrimToBudget(history, headerTokens: 0, budget: 3);

        trimmed.ShouldBe(["a002", "a003", "a004"]);
    }

    [Fact]
    public void Should_Count_Header_Tokens_Against_Budget()
    {
        var history = new List<string> { "a000", "a001", "a002" };

        var trimmed = ModelContextBudget.TrimToBudget(history, headerTokens: 2, budget: 3);

        trimmed.ShouldBe(["a002"]);
    }

    [Fact]
    public void Should_Keep_All_History_When_Budget_Is_Unlimited()
    {
        var history = new List<string> { "a000", "a001" };

        ModelContextBudget.TrimToBudget(history, headerTokens: 0, budget: 0).ShouldBe(history);
        ModelContextBudget.TrimToBudget(history, headerTokens: 0, budget: int.MaxValue).ShouldBe(history);
        ModelContextBudget.TrimToBudget([], headerTokens: 0, budget: 10).ShouldBeEmpty();
    }

    [Fact]
    public void Should_Estimate_Chat_History_Tokens_From_Contents()
    {
        var chatHistory = new ChatHistory();
        chatHistory.AddUserMessage("abcd");
        chatHistory.AddAssistantMessage("abcdefgh");

        ModelContextBudget.EstimateChatHistoryTokens(chatHistory).ShouldBe(3);
    }

    [Fact]
    public void Should_Leave_Short_Text_Unchanged_When_Truncating_For_Prompt()
    {
        ModelContextBudget.TruncateForPrompt(null).ShouldBeNull();
        ModelContextBudget.TruncateForPrompt("short").ShouldBe("short");
    }

    [Fact]
    public void Should_Keep_Head_And_Tail_When_Truncating_For_Prompt()
    {
        var text = new string('a', 7000) + new string('b', 2000);

        var truncated = ModelContextBudget.TruncateForPrompt(text);

        truncated.ShouldNotBeNull();
        truncated.ShouldStartWith(new string('a', 6000));
        truncated.ShouldContain("[truncated 1000 chars]");
        truncated.ShouldEndWith(new string('b', 2000));
    }
}