using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents.Execution;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationStepConditionEvaluatorTests
{
    private readonly AutomationStepConditionEvaluator _evaluator = new(new AutomationStepPromptBuilder());

    [Theory]
    [InlineData("StepResults.Step1.Success && StepResults.Step1.Result.Length == 2", true)]
    [InlineData("!StepResults.Step1.Success", false)]
    [InlineData("UserContext.Mode == \"fast\"", true)]
    [InlineData("EventData.Kind == \"created\" && EventName == \"Changed\"", true)]
    [InlineData("EventData.ChangedFilePath.EndsWith(\"report.pdf\")", true)]
    [InlineData("EventData.ChangeType == \"Created\" && EventData.WatchPath == \"C:/Downloads\"", true)]
    [InlineData("Automation.Name == \"Nightly\" && Agent.Name == \"Bot\"", true)]
    public async Task Valid_expression_should_return_its_value(string condition, bool expected) =>
        (await _evaluator.CheckStepConditionAsync(CreateStep(condition), CreateContext())).ShouldBe(expected);

    [Theory]
    [InlineData("Previous step failed or status is not 2xx")]
    [InlineData("StepResults.Step1.Success &&")]
    [InlineData("UserContext.Missing.Length > 0")]
    [InlineData("StepResults.Step1.Result")]
    public async Task Broken_expression_should_surface_an_error_instead_of_skipping(string condition)
    {
        var exception = await Should.ThrowAsync<AutomationConditionException>(
            async () => await _evaluator.CheckStepConditionAsync(CreateStep(condition), CreateContext())
        );

        exception.Message.ShouldContain(condition);
    }

    [Theory]
    [InlineData("StepResults.GetType().Assembly.FullName != null")]
    [InlineData("StepResults.Step1.Result.GetType().Name == \"String\"")]
    [InlineData("Automation.GetType() != null")]
    [InlineData("\"a\".GetType() != null")]
    [InlineData("typeof(System.IO.File) != null")]
    [InlineData("System.IO.File.Exists(\"x\")")]
    [InlineData("Activator.CreateInstance(null) != null")]
    public async Task Reflection_and_unlisted_types_should_not_be_reachable(string condition) =>
        await Should.ThrowAsync<AutomationConditionException>(
            async () => await _evaluator.CheckStepConditionAsync(CreateStep(condition), CreateContext())
        );

    [Fact]
    public void Validate_should_accept_valid_and_reject_natural_language_conditions()
    {
        Should.NotThrow(() => AutomationConditionExpression.Validate("!StepResults.Step1.Success"));
        Should.NotThrow(() => AutomationConditionExpression.Validate("UserContext.ChangedFilePath.EndsWith(\".pdf\")"));
        Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Validate("when the site is down"));
        Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Validate("StepResults.GetType() != null"));
        AutomationConditionExpression.IsValid(null).ShouldBeTrue();
        AutomationConditionExpression.IsValid("!StepResults.Step1.Success").ShouldBeTrue();
        AutomationConditionExpression.IsValid("when the site is down").ShouldBeFalse();
        AutomationConditionExpression.IsValid("StepResults.GetType() != null").ShouldBeFalse();
    }

    private static AutomationStepDto CreateStep(string condition) =>
        new() { Order = 2, Name = "Step", Condition = condition, IsConditionAIAssisted = false };

    private static AutomationExecutionContext CreateContext()
    {
        var context = new AutomationExecutionContext
        {
            Automation = new AutomationDto { Name = "Nightly", Description = "Runs" },
            Agent = new AgentDto { Name = "Bot", Description = "Bot" },
            GlobalContext =
            {
                ["EventName"] = "Changed",
                ["EventData"] = new Dictionary<string, string?>
                {
                    ["Kind"] = "created",
                    ["ChangedFilePath"] = "/home/user/Downloads/report.pdf",
                    ["ChangeType"] = "Created",
                    ["WatchPath"] = "C:/Downloads"
                }
            }
        };

        context.UserContext["Mode"] = "fast";
        context.StepResults[1] = StepExecutionResult.CreateSuccess("ok");

        return context;
    }
}