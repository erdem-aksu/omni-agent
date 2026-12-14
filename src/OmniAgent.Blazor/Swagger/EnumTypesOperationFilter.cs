using System.Linq;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace OmniAgent.Blazor.Swagger;

public class EnumTypesOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (operation.Parameters == null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters)
        {
            var schema = parameter.Schema;

            if (schema is OpenApiSchemaReference { Id: { Length: > 0 } schemaId } &&
                context.SchemaRepository.Schemas.TryGetValue(schemaId, out var referencedSchema))
            {
                schema = referencedSchema;
            }

            if (schema?.Enum?.Any() != true)
            {
                continue;
            }

            parameter.Description += schema.Description;
        }
    }
}