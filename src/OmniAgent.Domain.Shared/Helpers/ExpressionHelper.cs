using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Volo.Abp.Reflection;

namespace OmniAgent.Helpers;

public static class ExpressionHelper<TSource>
{
    public static LambdaExpression GetFieldExpression<TValue>(Expression<Func<TSource, TValue>> objectPath)
    {
        return objectPath;
    }

    public static LambdaExpression GetFieldExpression(string propertyName)
    {
        ArgumentException.ThrowIfNullOrEmpty(propertyName);

        var rootParameterExpression = Expression.Parameter(typeof(TSource));
        Expression expression = rootParameterExpression;

        var startIndex = 0;
        var bracketCount = 0;

        for (var i = 0; i < propertyName.Length; i++)
        {
            if (propertyName[i] == '[')
            {
                bracketCount++;
            }

            if (propertyName[i] == ']')
            {
                bracketCount--;
            }

            if (i == propertyName.Length - 1 || (propertyName[i] == '.' && bracketCount == 0))
            {
                var name = propertyName.Substring(startIndex, (i == propertyName.Length - 1 ? i + 1 : i) - startIndex);
                startIndex = i + 1;

                if (name.Contains('[') && name.Contains(']'))
                {
                    var openBracketIndex = name.IndexOf("[", StringComparison.Ordinal);
                    var closeBracketIndex = name.LastIndexOf("]", StringComparison.Ordinal);
                    var objectName = name[..openBracketIndex];
                    var keyOrIndex = name.Substring(openBracketIndex + 1, closeBracketIndex - openBracketIndex - 1);

                    expression = Expression.PropertyOrField(expression, objectName);

                    if (typeof(IDictionary).IsAssignableFrom(expression.Type))
                    {
                        var genericDictType = expression.Type.GetInterfaces()
                            .Union([expression.Type])
                            .FirstOrDefault(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IDictionary<,>));

                        var keyType = genericDictType != null
                            ? genericDictType.GetGenericArguments()[0]
                            : typeof(object);

                        var keyValue = keyOrIndex;
                        if (keyValue.StartsWith('"') && keyValue.EndsWith('"'))
                        {
                            keyValue = keyValue[1..^1];
                        }

                        expression = Expression.MakeIndex(expression, expression.Type.GetProperty("Item"), [Expression.Constant(TypeConversionHelper.ChangeType(keyValue, keyType))]);
                    }
                    else if (int.TryParse(keyOrIndex, out var index) && TypeHelper.IsEnumerable(expression.Type, out _, false))
                    {
                        if (expression.Type.IsArray)
                        {
                            expression = Expression.ArrayIndex(expression, Expression.Constant(index));
                        }
                        else
                        {
                            expression = Expression.Property(expression, "Item", Expression.Constant(index));
                        }
                    }
                }
                else
                {
                    var member = expression.Type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase)
                        ?? (MemberInfo?)expression.Type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);

                    if (member == null)
                    {
                        if (typeof(IDictionary).IsAssignableFrom(expression.Type))
                        {
                            var genericDictType = expression.Type.GetInterfaces()
                                .Union([expression.Type])
                                .FirstOrDefault(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IDictionary<,>));

                            var keyType = genericDictType != null
                                ? genericDictType.GetGenericArguments()[0]
                                : typeof(object);

                            expression = Expression.MakeIndex(expression, expression.Type.GetProperty("Item"), [Expression.Constant(TypeConversionHelper.ChangeType(name, keyType))]);
                        }
                        else if (int.TryParse(name, out var index) && typeof(IList).IsAssignableFrom(expression.Type))
                        {
                            if (expression.Type.IsArray)
                            {
                                expression = Expression.ArrayIndex(expression, Expression.Constant(index));
                            }
                            else
                            {
                                expression = Expression.Property(expression, "Item", Expression.Constant(index));
                            }
                        }
                        else
                        {
                            expression = Expression.PropertyOrField(expression, name);
                        }
                    }
                    else
                    {
                        expression = Expression.PropertyOrField(expression, name);
                    }
                }
            }
        }

        return Expression.Lambda(expression, rootParameterExpression);
    }

    public static Expression<Action<TSource, TValue>> GetFieldSetExpression<TValue>(string propertyName)
    {
        var fieldExpression = GetFieldExpression(propertyName);

        var propertyValueExpression = Expression.Parameter(typeof(TValue), "value");

        var setExpression = Expression.Assign(fieldExpression.Body, propertyValueExpression);

        return Expression.Lambda<Action<TSource, TValue>>(
            setExpression,
            fieldExpression.Parameters[0],
            propertyValueExpression
        );
    }

    public static LambdaExpression GetFieldSetExpression(string propertyName)
    {
        var fieldExpression = GetFieldExpression(propertyName);

        var propertyValueExpression = Expression.Parameter(fieldExpression.Body.Type, "value");

        var setExpression = Expression.Assign(fieldExpression.Body, propertyValueExpression);

        return Expression.Lambda(
            setExpression,
            fieldExpression.Parameters[0],
            propertyValueExpression
        );
    }

    public static object? GetFieldValue(TSource source, string propertyName)
    {
        var expression = GetFieldExpression(propertyName);

        return expression.Compile().DynamicInvoke(source);
    }

    public static TValue? GetFieldValue<TValue>(TSource source, string propertyName)
    {
        return (TValue?) GetFieldValue(source, propertyName);
    }

    public static void SetFieldValue<TValue>(TSource source, string propertyName, TValue value)
    {
        var expression = GetFieldSetExpression<TValue>(propertyName);

        expression.Compile().DynamicInvoke(source, value);
    }

    public static void SetFieldValue(TSource source, string propertyName, object? value)
    {
        var expression = GetFieldSetExpression(propertyName);

        expression.Compile().DynamicInvoke(source, value);
    }

    public static string GetFieldName<TResult>(Expression<Func<TSource, TResult>> expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        return Type.GetType("Microsoft.AspNetCore.Mvc.ViewFeatures.ExpressionHelper, Microsoft.AspNetCore.Mvc.ViewFeatures")
                   ?.GetMethod("GetExpressionText", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                   ?.Invoke(null, [expression, null])
                   ?.ToString()
               ?? PropertyPath<TSource>.GetString(expression);
    }
}