using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Data;

namespace OmniAgent.Agents;

public class McpAuthDelegatingHandler : DelegatingHandler
{
    private readonly Guid _mcpServerId;
    private readonly IAgentMcpAppService _agentMcpAppService;
    private readonly bool _disposeInnerHandler;
    private string? _accessToken;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public McpAuthDelegatingHandler(
        Guid mcpServerId,
        string? initialAccessToken,
        IAgentMcpAppService agentMcpAppService,
        HttpMessageHandler innerHandler,
        bool disposeInnerHandler = false) : base(innerHandler)
    {
        _mcpServerId = mcpServerId;
        _accessToken = initialAccessToken;
        _agentMcpAppService = agentMcpAppService;
        _disposeInnerHandler = disposeInnerHandler;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var tokenUsedForRequest = _accessToken;
        SetAuthorizationHeader(request, tokenUsedForRequest);

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrEmpty(tokenUsedForRequest))
        {
            return response;
        }

        var newToken = await RefreshTokenAsync(tokenUsedForRequest, cancellationToken);
        if (string.IsNullOrEmpty(newToken) || string.Equals(newToken, tokenUsedForRequest, StringComparison.Ordinal))
        {
            return response;
        }

        var retryRequest = await CloneRequestAsync(request);
        SetAuthorizationHeader(retryRequest, newToken);

        response.Dispose();
        response = await base.SendAsync(retryRequest, cancellationToken);

        return response;
    }

    private void SetAuthorizationHeader(HttpRequestMessage request, string? accessToken)
    {
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }
    }

    private async Task<string?> RefreshTokenAsync(string failedToken, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (!string.Equals(_accessToken, failedToken, StringComparison.Ordinal) && !string.IsNullOrEmpty(_accessToken))
            {
                return _accessToken;
            }

            var refreshedServer = await _agentMcpAppService.RefreshMcpServerTokenAsync(_mcpServerId);
            var refreshedToken = refreshedServer?.GetProperty<string>("OAuthAccessToken");

            if (!string.IsNullOrEmpty(refreshedToken))
            {
                _accessToken = refreshedToken;
            }

            return refreshedToken;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version
        };

        if (request.Content != null)
        {
            var content = await request.Content.ReadAsByteArrayAsync();
            clone.Content = new ByteArrayContent(content);

            foreach (var header in request.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var property in request.Options)
        {
            clone.Options.Set(new HttpRequestOptionsKey<object?>(property.Key), property.Value);
        }

        return clone;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshLock.Dispose();
        }

        if (_disposeInnerHandler)
        {
            base.Dispose(disposing);
        }
    }
}