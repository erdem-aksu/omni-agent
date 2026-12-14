using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenApi;
using OmniAgent.Services;
using Swashbuckle.AspNetCore.SwaggerGen;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.Threading;

namespace OmniAgent.Swagger;

public class MultipleDocumentFilter : IDocumentFilter, ITransientDependency
{
    private readonly IConfiguration _configuration;
    private readonly ILanguageProvider _languageProvider;

    public MultipleDocumentFilter(IConfiguration configuration, ILanguageProvider languageProvider)
    {
        _configuration = configuration;
        _languageProvider = languageProvider;
    }

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        switch (context.DocumentName)
        {
            case "internal":
                ConfigureInternalApiDocument(swaggerDoc);
                break;
        }
    }

    private void ConfigureInternalApiDocument(OpenApiDocument swaggerDoc)
    {
        swaggerDoc.Components ??= new OpenApiComponents();
        swaggerDoc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        swaggerDoc.Components?.SecuritySchemes?.Add(
            "oauth2",
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Flows = new OpenApiOAuthFlows
                {
                    ClientCredentials = new OpenApiOAuthFlow
                    {
                        TokenUrl = new Uri($"{_configuration["AuthServer:Authority"]?.EnsureEndsWith('/')}connect/token"),
                        Scopes = new Dictionary<string, string>
                        {
                            { "OmniAgent", "API" }
                        }
                    }
                }
            }
        );

        swaggerDoc.Security = new List<OpenApiSecurityRequirement>
        {
            new()
            {
                {
                    new OpenApiSecuritySchemeReference("oauth2", swaggerDoc),
                    []
                }
            }
        };

        var languages = AsyncHelper.RunSync(() => _languageProvider.GetLanguagesAsync());
        var languageDescription = languages.Aggregate("", (c, l) => c + $"<span>{l.CultureName} = {l.DisplayName}</span>, ").RemovePostFix(", ");

        swaggerDoc.Components?.SecuritySchemes?.Add(
            LanguageHeaderRequestCultureProvider.LanguageHeaderName,
            new OpenApiSecurityScheme
            {
                Description = $"Culture code: {languageDescription}",
                Name = LanguageHeaderRequestCultureProvider.LanguageHeaderName,
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey
            }
        );

        swaggerDoc.Security ??= new List<OpenApiSecurityRequirement>();
        swaggerDoc.Security.Add(
            new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecuritySchemeReference(LanguageHeaderRequestCultureProvider.LanguageHeaderName, swaggerDoc),
                    []
                }
            }
        );
    }
}