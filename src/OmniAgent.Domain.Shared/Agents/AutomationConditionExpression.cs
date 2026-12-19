using System;
using System.Dynamic;
using System.Linq.Expressions;
using System.Reflection;
using DynamicExpresso;

namespace OmniAgent.Agents;

public static class AutomationConditionExpression
{
    public static bool Evaluate(string condition, AutomationConditionScope scope)
    {
        try
        {
            return (bool) Parse(condition, scope).Invoke()!;
        }
        catch (Exception ex) when (ex is not AutomationConditionException)
        {
            throw new AutomationConditionException($"Condition '{condition}' could not be evaluated: {ex.Message}", ex);
        }
    }

    public static void Validate(string condition)
    {
        try
        {
            Parse(condition, AutomationConditionScope.Empty);
        }
        catch (Exception ex) when (ex is not AutomationConditionException)
        {
            throw new AutomationConditionException($"Condition '{condition}' is not a valid expression: {ex.Message}", ex);
        }
    }

    public static bool IsValid(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition))
        {
            return true;
        }

        try
        {
            Validate(condition);
            return true;
        }
        catch (AutomationConditionException)
        {
            return false;
        }
    }

    private static Lambda Parse(string condition, AutomationConditionScope scope)
    {
        var interpreter = new Interpreter().EnableAssignment(AssignmentOperators.None);

        interpreter.SetVariable(nameof(AutomationConditionScope.StepResults), scope.StepResults);
        interpreter.SetVariable(nameof(AutomationConditionScope.UserContext), scope.UserContext);
        interpreter.SetVariable(nameof(AutomationConditionScope.EventData), scope.EventData);
        interpreter.SetVariable(nameof(AutomationConditionScope.EventName), scope.EventName, typeof(string));
        interpreter.SetVariable(nameof(AutomationConditionScope.Automation), scope.Automation);
        interpreter.SetVariable(nameof(AutomationConditionScope.Agent), scope.Agent);

        var lambda = interpreter.Parse(condition, typeof(bool));

        new ReflectionGuard().Visit(lambda.Expression);

        return lambda;
    }

    private sealed class ReflectionGuard : ExpressionVisitor
    {
        protected override Expression VisitDynamic(DynamicExpression node)
        {
            if (node.Binder is InvokeMemberBinder { Name: nameof(GetType) })
            {
                throw Forbidden(nameof(GetType));
            }

            return base.VisitDynamic(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.Name == nameof(GetType) || IsReflective(node.Method.DeclaringType) || IsReflective(node.Type))
            {
                throw Forbidden(node.Method.Name);
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (IsReflective(node.Type))
            {
                throw Forbidden(node.Member.Name);
            }

            return base.VisitMember(node);
        }

        protected override Expression VisitConstant(ConstantExpression node)
        {
            if (node.Value is not null && IsReflective(node.Value.GetType()))
            {
                throw Forbidden(node.Value.GetType().Name);
            }

            return base.VisitConstant(node);
        }

        private static bool IsReflective(Type? type) =>
            type != null
            && (typeof(Type).IsAssignableFrom(type)
                || typeof(MemberInfo).IsAssignableFrom(type)
                || typeof(Assembly).IsAssignableFrom(type));

        private static AutomationConditionException Forbidden(string name) =>
            new($"'{name}' cannot be used in a condition");
    }
}