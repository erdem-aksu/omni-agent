using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenApi;
using OmniAgent.Blazor.Services;
using Swashbuckle.AspNetCore.SwaggerGen;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.Threading;

namespace OmniAgent.Blazor.Swagger;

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
        swaggerDoc.Components ??= new OpenApiComponents();
        swaggerDoc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        swaggerDoc.Components.SecuritySchemes.Add(
            "oauth2",
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Flows = new OpenApiOAuthFlows
                {
                    Password = new OpenApiOAuthFlow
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

        swaggerDoc.Components.SecuritySchemes.Add(
            "Bearer",
            new OpenApiSecurityScheme
            {
                BearerFormat = "JWT",
                Description = "JWT Authorization header using the Bearer scheme. Enter your token in the text input below.\r\n\r\n Example: \"Bearer {token}\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer"
            }
        );

        swaggerDoc.Security = new List<OpenApiSecurityRequirement>
        {
            new()
            {
                {
                    new OpenApiSecuritySchemeReference("Bearer", swaggerDoc),
                    []
                },
                {
                    new OpenApiSecuritySchemeReference("oauth2", swaggerDoc),
                    []
                }
            }
        };

        switch (context.DocumentName)
        {
            case "api":
                ConfigureApiDocument(swaggerDoc);
                break;
        }
    }

    private void ConfigureApiDocument(OpenApiDocument swaggerDoc)
    {
        var languages = AsyncHelper.RunSync(() => _languageProvider.GetLanguagesAsync());
        var languageDescription = languages.Aggregate("", (c, l) => c + $"<span>{l.CultureName} = {l.DisplayName}</span>, ").RemovePostFix(", ");

        swaggerDoc.Components ??= new OpenApiComponents();
        swaggerDoc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        swaggerDoc.Components.SecuritySchemes.Add(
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