using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using OmniAgent.Account;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace OmniAgent.Blazor.Controllers;

[Route("api/account")]
[RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
public class AccountController : OmniAgentControllerBase
{
    private readonly TokenController _tokenController;
    private readonly IOpenIddictServerFactory _openIddictServerFactory;
    private readonly IOpenIddictServerDispatcher _dispatcher;
    private readonly IConfiguration _configuration;

    public AccountController(
        TokenController tokenController,
        IOpenIddictServerFactory openIddictServerFactory,
        IOpenIddictServerDispatcher dispatcher,
        IConfiguration configuration)
    {
        _tokenController = tokenController;
        _openIddictServerFactory = openIddictServerFactory;
        _dispatcher = dispatcher;
        _configuration = configuration;
    }

    [HttpPost]
    [Route("login")]
    public async Task<IActionResult> LoginAsync(LoginDto input)
    {
        ValidateModel();

        _tokenController.ControllerContext = ControllerContext;

        await SetOpenIddictTransaction(
            OpenIddictServerEndpointType.Token,
            new OpenIddictRequest
            {
                ClientId = _configuration["AuthServer:ApiClientId"],
                GrantType = OpenIddictConstants.GrantTypes.Password,
                Username = input.Email,
                Password = input.Password,
                Scope = "profile roles email phone offline_access OmniAgent"
            }
        );

        return HandleBaseResult(await _tokenController.HandleAsync());
    }

    [HttpPost]
    [Route("refresh-token")]
    public async Task<IActionResult> RefreshTokenAsync(RefreshTokenDto input)
    {
        ValidateModel();

        _tokenController.ControllerContext = ControllerContext;

        await SetOpenIddictTransaction(
            OpenIddictServerEndpointType.Token,
            new OpenIddictRequest
            {
                ClientId = _configuration["AuthServer:ApiClientId"],
                GrantType = OpenIddictConstants.GrantTypes.RefreshToken,
                RefreshToken = input.RefreshToken,
                Scope = "profile roles email phone offline_access OmniAgent"
            }
        );

        return HandleBaseResult(await _tokenController.HandleAsync());
    }

    private async Task SetOpenIddictTransaction(OpenIddictServerEndpointType endpointType, OpenIddictRequest request)
    {
        var transaction = await _openIddictServerFactory.CreateTransactionAsync();
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(Request);
        transaction.Request = request;

        HttpContext.Features.Set(new OpenIddictServerAspNetCoreFeature { Transaction = transaction });

        await _dispatcher.DispatchAsync(
            new OpenIddictServerEvents.ProcessRequestContext(transaction)
            {
                CancellationToken = HttpContext.RequestAborted
            }
        );

        transaction.EndpointType = endpointType;
    }

    private IActionResult HandleBaseResult(IActionResult result)
    {
        if (result is ForbidResult forbidResult && forbidResult.Properties?.Items.TryGetValue(OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription, out var errorDescription) == true && !string.IsNullOrWhiteSpace(errorDescription))
        {
            var localizedError = L[$"OpenIddict:{errorDescription}"];
            forbidResult.Properties.Items[OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = localizedError.ResourceNotFound ? errorDescription : localizedError.Value;
        }

        return result;
    }
}