using System;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Authentication;
using Volo.Abp.Threading;

namespace OmniAgent.SemanticKernel.Mcp;

public class McpAuthTokenCache : ITokenCache
{
    private readonly Func<TokenContainer, Task>? _tokensStored;

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private TokenContainer? _tokens;

    public McpAuthTokenCache()
    {
    }

    public McpAuthTokenCache(TokenContainer initialTokens, Func<TokenContainer, Task>? tokensStored = null)
    {
        _tokens = initialTokens;
        _tokensStored = tokensStored;
    }

    public async ValueTask StoreTokensAsync(TokenContainer tokens, CancellationToken cancellationToken)
    {
        using (await _semaphore.LockAsync(cancellationToken))
        {
            var previousAccessToken = _tokens?.AccessToken;
            _tokens = tokens;
            if (_tokensStored != null && previousAccessToken != tokens.AccessToken)
            {
                try
                {
                    await _tokensStored(tokens);
                }
                catch
                {
                    // ignored
                }
            }
        }
    }

    public ValueTask<TokenContainer?> GetTokensAsync(CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(_tokens);
    }
}