using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Duende.IdentityModel.Client;
using OmniAgent.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace OmniAgent.Blazor.Helpers;

public static class OpenIdConnectHelper
{
    public static Func<RedirectContext, Task> HandlePasswordFlow()
    {
        return async ctx =>
        {
            ctx.HandleResponse();

            var username = ctx.Properties.GetParameter<string>(OpenIdConnectParameterNames.Username);
            var password = ctx.Properties.GetParameter<string>(OpenIdConnectParameterNames.Password);

            var correlationCookieOptions = ctx.Options.CorrelationCookie.Build(ctx.HttpContext, DateTimeOffset.UtcNow);
            var correlationCookieName = ctx.Options.CorrelationCookie.Name + ctx.Properties.Items.GetOrDefault(".xsrf");

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                ctx.Response.Cookies.Delete(correlationCookieName, correlationCookieOptions);
                ctx.Response.Redirect(
                    QueryHelpers.AddQueryString(
                        "/login",
                        new Dictionary<string, string?>
                        {
                            { "redirectUrl", ctx.Properties.RedirectUri }
                        }
                    )
                );
                return;
            }

            var openIdConnectConfiguration = ctx.Options.ConfigurationManager == null
                ? null
                : await ctx.Options.ConfigurationManager.GetConfigurationAsync(CancellationToken.None);

            if (openIdConnectConfiguration == null)
            {
                ctx.Response.Cookies.Delete(correlationCookieName, correlationCookieOptions);
                ctx.Response.Redirect(
                    QueryHelpers.AddQueryString(
                        "/login",
                        new Dictionary<string, string?>
                        {
                            { "redirectUrl", ctx.Properties.RedirectUri }
                        }
                    )
                );
                return;
            }

            var tokenResponse = await ctx.Options.Backchannel.RequestPasswordTokenAsync(
                new PasswordTokenRequest
                {
                    Address = openIdConnectConfiguration.TokenEndpoint,
                    ClientId = ctx.Options.ClientId!,
                    ClientSecret = ctx.Options.ClientSecret,
                    Scope = string.Join(" ", ctx.Options.Scope),
                    UserName = username,
                    Password = password
                }
            );

            if (tokenResponse.IsError)
            {
                var localizer = ctx.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
                var localizedError = localizer[$"OpenIddict:{tokenResponse.ErrorDescription}"];

                ctx.Response.Cookies.Delete(correlationCookieName, correlationCookieOptions);
                ctx.Response.Redirect(
                    QueryHelpers.AddQueryString(
                        "/login",
                        new Dictionary<string, string?>
                        {
                            { "error", !localizedError.ResourceNotFound ? localizedError : tokenResponse.ErrorDescription },
                            { "redirectUrl", ctx.Properties.RedirectUri }
                        }
                    )
                );

                return;
            }

            var signinParams = new OpenIdConnectMessage(tokenResponse.Raw)
            {
                IssuerAddress = ctx.Options.CallbackPath,
                RedirectUri = ctx.Properties.RedirectUri,
                State = ctx.Options.StateDataFormat.Protect(new AuthenticationProperties(ctx.Properties.Items))
            };

            var formPost = signinParams.BuildFormPost();
            var buffer = Encoding.UTF8.GetBytes(formPost);

            ctx.Response.ContentLength = buffer.Length;
            ctx.Response.ContentType = "text/html;charset=UTF-8";

            ctx.Response.Headers.CacheControl = "no-cache, no-store";
            ctx.Response.Headers.Pragma = "no-cache";
            ctx.Response.Headers.Expires = "Thu, 01 Jan 1970 00:00:00 GMT";

            await ctx.Response.Body.WriteAsync(buffer);
        };
    }
}