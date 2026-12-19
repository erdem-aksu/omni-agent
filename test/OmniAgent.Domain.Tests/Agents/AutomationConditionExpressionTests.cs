using System.Collections.Generic;
using System.Dynamic;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationConditionExpressionTests
{
    [Theory]
    [InlineData("false && UserContext.Missing.Length > 0", false)]
    [InlineData("true || UserContext.Missing.Length > 0", true)]
    [InlineData("EventName == null", true)]
    [InlineData("EventName != null && EventName.Length > 0", false)]
    [InlineData("UserContext.Count > 3", true)]
    [InlineData("UserContext.Mode == \"fast\" && !(UserContext.Count < 3)", true)]
    [InlineData("Automation.Description == null", true)]
    public void Evaluate_should_return_the_value_of_valid_expressions(string condition, bool expected) =>
        AutomationConditionExpression.Evaluate(condition, CreateScope()).ShouldBe(expected);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1 + 1")]
    [InlineData("\"true\"")]
    [InlineData("UserContext.Mode")]
    [InlineData("eventname == null")]
    [InlineData("UserContext.Missing == null")]
    [InlineData("1 / UserContext.Zero == 1")]
    [InlineData("true &&")]
    [InlineData("(true")]
    public void Evaluate_should_wrap_every_failure_in_a_condition_exception(string condition)
    {
        var exception = Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Evaluate(condition, CreateScope()));

        exception.Message.ShouldContain($"Condition '{condition}' could not be evaluated");
    }

    [Fact]
    public void Evaluate_should_keep_the_original_failure_as_the_inner_exception()
    {
        var exception = Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Evaluate("true &&", CreateScope()));

        exception.InnerException.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("UserContext.Mode = \"slow\"")]
    [InlineData("(UserContext.Mode = \"slow\") == \"slow\"")]
    [InlineData("EventName = \"changed\"")]
    public void Assignments_should_never_change_the_scope(string condition)
    {
        var scope = CreateScope();

        Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Evaluate(condition, scope));

        ((IDictionary<string, object?>) scope.UserContext)["Mode"].ShouldBe("fast");
        scope.EventName.ShouldBeNull();
    }

    [Theory]
    [InlineData("UserContext.GetType() != null")]
    [InlineData("Automation.GetType().Assembly != null")]
    [InlineData("Agent.GetType().GetProperties().Length > 0")]
    [InlineData("EventName.GetType() != null")]
    [InlineData("typeof(string).Assembly != null")]
    public void Reflection_should_be_rejected_when_evaluating(string condition) =>
        Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Evaluate(condition, CreateScope()));

    [Theory]
    [InlineData("UserContext.Missing.Length > 0")]
    [InlineData("1 / UserContext.Zero == 1")]
    [InlineData("UserContext.Mode == \"fast\"")]
    public void Validate_should_only_check_syntax_not_runtime_values(string condition) =>
        Should.NotThrow(() => AutomationConditionExpression.Validate(condition));

    [Theory]
    [InlineData("")]
    [InlineData("1 + 1")]
    [InlineData("true &&")]
    [InlineData("UserContext.Mode = \"slow\"")]
    public void Validate_should_reject_expressions_that_cannot_be_conditions(string condition)
    {
        var exception = Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Validate(condition));

        exception.Message.ShouldContain($"Condition '{condition}' is not a valid expression");
    }

    [Fact]
    public void Validate_should_explain_why_reflection_is_refused()
    {
        var exception = Should.Throw<AutomationConditionException>(() => AutomationConditionExpression.Validate("UserContext.GetType() != null"));

        exception.Message.ShouldBe("'GetType' cannot be used in a condition");
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("EventName == null", true)]
    [InlineData("when the file is large", false)]
    [InlineData("1 + 1", false)]
    public void IsValid_should_treat_a_blank_condition_as_valid(string? condition, bool expected) =>
        AutomationConditionExpression.IsValid(condition).ShouldBe(expected);

    private static AutomationConditionScope CreateScope()
    {
        var userContext = new ExpandoObject();
        var values = (IDictionary<string, object?>) userContext;
        values["Mode"] = "fast";
        values["Count"] = 5;
        values["Zero"] = 0;

        return new AutomationConditionScope(
            new ExpandoObject(),
            userContext,
            new ExpandoObject(),
            null,
            new AutomationConditionSubject("Nightly", null),
            new AutomationConditionSubject("Bot", "Bot")
        );
    }
}