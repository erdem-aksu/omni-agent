using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using OmniAgent.Extensions;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace OmniAgent.Blazor.Swagger;

public class EnumTypesSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (!context.Type.IsEnum)
        {
            return;
        }

        var enumValues = Enum.GetValues(context.Type).Cast<Enum>();
        var enumDescriptions = new List<string>();
        var enumNames = new JsonArray();

        foreach (var enumValue in enumValues)
        {
            var enumName = enumValue.GetStringValue();

            var enumDescription = $"{Convert.ToInt32(enumValue)} = {enumName}";

            enumDescriptions.Add(enumDescription);
            enumNames.Add(enumName);
        }

        schema.Extensions?.Add("x-enumNames", new JsonNodeExtension(enumNames));
        schema.Extensions?.Add("x-enum-varnames", new JsonNodeExtension(enumNames));

        schema.Description = $"<ul><li>{string.Join("</li><li>", enumDescriptions)}</li></ul>";
    }
}