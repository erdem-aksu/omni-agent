using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using HandlebarsDotNet;

namespace OmniAgent.SemanticKernel;

public static class KernelHandlebarsHelpers
{
    private static readonly JsonSerializerOptions s_jsonSerializerOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static void Register(IHandlebars handlebarsInstance)
    {
        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("json"))
        {
            handlebarsInstance.RegisterHelper(
                "json",
                (in _, in _, in arguments) =>
                {
                    if (arguments.Length == 0)
                    {
                        throw new HandlebarsRuntimeException("`json` helper requires a value to be passed in.");
                    }

                    var v = arguments[0] switch
                    {
                        string stringObject => stringObject,
                        _ => JsonSerializer.Serialize(arguments[0], s_jsonSerializerOptions)
                    };

                    return v;
                }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("concat"))
        {
            handlebarsInstance.RegisterHelper(
                "concat",
                (in _, in _, in arguments) => string.Concat(arguments)
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("array"))
        {
            handlebarsInstance.RegisterHelper(
                "array",
                (in _, in _, in arguments) => arguments.ToArray()
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("range"))
        {
            handlebarsInstance.RegisterHelper(
                "range",
                (in _, in _, in arguments) =>
                {
                    if (!int.TryParse(arguments[0].ToString(), NumberStyles.Integer, handlebarsInstance.Configuration.FormatProvider, out var start) ||
                        !int.TryParse(arguments[1].ToString(), NumberStyles.Integer, handlebarsInstance.Configuration.FormatProvider, out var end))
                    {
                        return Enumerable.Empty<int>();
                    }

                    var count = end - start + 1; // +1 to make it inclusive
                    return count > 0 ? Enumerable.Range(start, count) : [];
                }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("or"))
        {
            handlebarsInstance.RegisterHelper(
                "or",
                (in _, in _, in arguments) =>
                {
                    return arguments.Any(
                        arg =>
                        {
                            return arg switch
                            {
                                bool booleanArg => booleanArg,
                                _ => arg is not null
                            };
                        }
                    );
                }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("add"))
        {
            handlebarsInstance.RegisterHelper(
                "add",
                (in _, in _, in arguments) => { return arguments.Sum(arg => decimal.Parse(arg.ToString()!, handlebarsInstance.Configuration.FormatProvider)); }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("subtract"))
        {
            handlebarsInstance.RegisterHelper(
                "subtract",
                (in _, in _, in arguments) => { return arguments.Aggregate((a, b) => decimal.Parse(a.ToString()!, handlebarsInstance.Configuration.FormatProvider) - decimal.Parse(b.ToString()!, handlebarsInstance.Configuration.FormatProvider)); }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("equals"))
        {
            handlebarsInstance.RegisterHelper(
                "equals",
                (in _, in _, in arguments) =>
                {
                    if (arguments.Length < 2)
                    {
                        return false;
                    }

                    var left = arguments[0];
                    var right = arguments[1];

                    return left == right || (left is not null && left.Equals(right));
                }
            );
        }

        if (!handlebarsInstance.Configuration.Helpers.ContainsKey("slice"))
        {
            handlebarsInstance.RegisterHelper(
                "slice",
                (in _, in _, in arguments) =>
                {
                    if (arguments.Length < 2)
                    {
                        return string.Empty;
                    }

                    var str = arguments[0]?.ToString() ?? string.Empty;
                    if (!int.TryParse(arguments[1].ToString(), NumberStyles.Integer, handlebarsInstance.Configuration.FormatProvider, out var start))
                    {
                        return string.Empty;
                    }

                    if (arguments.Length >= 3 &&
                        int.TryParse(arguments[2].ToString(), NumberStyles.Integer, handlebarsInstance.Configuration.FormatProvider, out var length))
                    {
                        try
                        {
                            return str.Substring(start, Math.Min(length, str.Length - start));
                        }
                        catch
                        {
                            return string.Empty;
                        }
                    }

                    try
                    {
                        return start >= 0 ? str.Substring(start) : str.Substring(Math.Max(0, str.Length + start));
                    }
                    catch
                    {
                        return string.Empty;
                    }
                }
            );
        }
    }
}