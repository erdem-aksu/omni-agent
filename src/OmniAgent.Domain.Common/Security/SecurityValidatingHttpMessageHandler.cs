using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Security;

public class SecurityValidatingHttpMessageHandler : DelegatingHandler, ITransientDependency
{
    private readonly string[] _allowedPrivateHosts;

    public SecurityValidatingHttpMessageHandler(IConfiguration configuration)
    {
        _allowedPrivateHosts = (configuration["Security:AllowPrivateNetworkHosts"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.RequestUri != null)
        {
            await HttpSecurityValidator.ValidateUrlAsync(request.RequestUri.ToString(), _allowedPrivateHosts);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
