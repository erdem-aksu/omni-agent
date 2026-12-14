using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;

namespace OmniAgent.Blazor.Services;

public class LanguageHeaderRequestCultureProvider : RequestCultureProvider
{
    public const string LanguageHeaderName = "X-Culture";

    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        if (httpContext == null)
        {
            throw new ArgumentNullException(nameof(httpContext));
        }

        string? cultureHeader = httpContext.Request.Headers[LanguageHeaderName];

        if (string.IsNullOrWhiteSpace(cultureHeader))
        {
            return NullProviderCultureResult;
        }

        return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(cultureHeader));
    }
}