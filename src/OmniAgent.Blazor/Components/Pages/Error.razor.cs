using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.Http;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Error
{
    [Inject]
    private IHttpExceptionStatusCodeFinder StatusCodeFinder { get; set; } = null!;

    [Inject]
    private IExceptionToErrorInfoConverter ErrorInfoConverter { get; set; } = null!;

    [Inject]
    private IOptions<AbpExceptionHandlingOptions> ExceptionHandlingOptions { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? HttpContext { get; set; }

    [Parameter]
    public int Code { get; set; }

    [SupplyParameterFromQuery(Name = "error")]
    private string? ErrorMessage { get; set; }

    private RemoteServiceErrorInfo ErrorInfo { get; set; } = new();

    protected override Task OnParametersSetAsync()
    {
        var exHandlerFeature = HttpContext?.Features.Get<IExceptionHandlerFeature>();

        var exception = exHandlerFeature != null
            ? exHandlerFeature.Error
            : new UserFriendlyException(ErrorMessage ?? L["SystemErrorMessage"]);

        switch (Code)
        {
            case StatusCodes.Status429TooManyRequests:
                exception = new UserFriendlyException(L["RateLimitExceeded"]);
                break;
            case StatusCodes.Status404NotFound:
                exception = new UserFriendlyException(L["NotFoundPageMessage"]);
                break;
        }

        ErrorInfo = ErrorInfoConverter.Convert(
            exception,
            options =>
            {
                options.SendExceptionsDetailsToClients = ExceptionHandlingOptions.Value.SendExceptionsDetailsToClients;
                options.SendStackTraceToClients = ExceptionHandlingOptions.Value.SendStackTraceToClients;
            }
        );

        if (Code <= 0 && HttpContext != null)
        {
            Code = (int) StatusCodeFinder.GetStatusCode(HttpContext, exception);
        }

        if (!Enum.IsDefined(typeof(HttpStatusCode), Code))
        {
            Code = (int) HttpStatusCode.InternalServerError;
        }

        HttpContext?.Response.StatusCode = Code;

        return Task.CompletedTask;
    }
}