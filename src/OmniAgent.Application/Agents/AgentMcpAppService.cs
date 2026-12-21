using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol.Client;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Security;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Caching;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentMcpAppService : OmniAgentAppService, IAgentMcpAppService
{
    private const string TestStatusPropertyName = "McpTestStatus";

    private readonly IRepository<AgentMcpServer, Guid> _agentMcpServerRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly IDistributedCache<string> _authCache;

    public AgentMcpAppService(
        IRepository<AgentMcpServer, Guid> agentMcpServerRepository,
        IRepository<Agent, Guid> agentRepository,
        IStringEncryptionService stringEncryptionService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        IDistributedCache<string> authCache)
    {
        _agentMcpServerRepository = agentMcpServerRepository;
        _agentRepository = agentRepository;
        _stringEncryptionService = stringEncryptionService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _authCache = authCache;
    }

    [Authorize]
    public async Task<AgentMcpAuthUrlDto?> GetMcpAuthUrlAsync(GetMcpAuthUrlRequestDto input)
    {
        if (input.AgentId.HasValue)
        {
            var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
            var userId = CurrentUser.GetId();

            if (!await _agentRepository.AnyAsync(x => x.Id == input.AgentId.Value && (canManageAgents || x.UserId == userId)))
            {
                throw new EntityNotFoundException(typeof(Agent), input.AgentId.Value);
            }
        }

        var stateKey = Guid.NewGuid();

        var client = _httpClientFactory.CreateClient("McpClient");
        var endpoint = new Uri(input.Endpoint);
        var discoveryUrl = $"{endpoint.GetLeftPart(UriPartial.Authority)}/.well-known/oauth-authorization-server";

        JObject? discovery;
        try
        {
            var response = await client.GetStringAsync(discoveryUrl);
            discovery = JsonConvert.DeserializeObject<JObject>(response);
        }
        catch
        {
            return null;
        }

        if (discovery == null || string.IsNullOrEmpty(discovery.Value<string>("registration_endpoint")) || string.IsNullOrEmpty(discovery.Value<string>("authorization_endpoint")) || string.IsNullOrEmpty(discovery.Value<string>("token_endpoint")))
        {
            return null;
        }

        if (discovery.Value<JArray>("code_challenge_methods_supported") is { } pkceMethods &&
            pkceMethods.All(m => m.Value<string>() != OAuthPkce.ChallengeMethod))
        {
            return null;
        }

        var redirectUri = $"{(_configuration["App:InternalApiUrl"] ?? _configuration["App:SelfUrl"])!.TrimEnd('/')}/api/integration/mcp/auth";
        var registrationRequest = new
        {
            redirect_uris = new[] { redirectUri },
            client_name = "Agent MCP Client",
            grant_types = new[] { "authorization_code", "refresh_token" },
            response_types = new[] { "code" },
            token_endpoint_auth_method = "none"
        };

        var registrationContent = new StringContent(JsonConvert.SerializeObject(registrationRequest), Encoding.UTF8, "application/json");
        var registrationEndpoint = discovery.Value<string>("registration_endpoint")!;
        string clientId;

        try
        {
            var registrationResponse = await client.PostAsync(registrationEndpoint, registrationContent);
            registrationResponse.EnsureSuccessStatusCode();
            var registrationResponseContent = await registrationResponse.Content.ReadAsStringAsync();
            var registration = JsonConvert.DeserializeObject<JObject>(registrationResponseContent);
            clientId = registration?.Value<string>("client_id") ?? throw new Exception();
        }
        catch
        {
            return null;
        }

        var codeVerifier = OAuthPkce.CreateVerifier();
        var data = new
        {
            agentId = input.AgentId,
            endpoint = input.Endpoint,
            clientId,
            tokenEndpoint = discovery.Value<string>("token_endpoint"),
            redirectUri,
            codeVerifier
        };

        await _authCache.SetAsync(
            $"McpOAuth:{stateKey}",
            JsonConvert.SerializeObject(data),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            }
        );

        var authorizationEndpoint = discovery.Value<string>("authorization_endpoint");

        if (string.IsNullOrEmpty(authorizationEndpoint))
        {
            return null;
        }

        var scope = discovery.Value<JArray>("scopes_supported") is { } scopesSupported && scopesSupported.Any(s => s.Value<string>() == "mcp") ? "mcp" : "openid";
        var url = authorizationEndpoint.AddQueryParam(
            new Dictionary<string, object?>
            {
                ["response_type"] = "code",
                ["client_id"] = clientId,
                ["redirect_uri"] = redirectUri,
                ["scope"] = scope,
                ["state"] = stateKey.ToString(),
                ["code_challenge"] = OAuthPkce.CreateChallenge(codeVerifier),
                ["code_challenge_method"] = OAuthPkce.ChallengeMethod
            }
        );

        return new AgentMcpAuthUrlDto { Url = url, StateKey = stateKey };
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<AgentMcpServerDto?> RefreshMcpServerTokenAsync(Guid mcpServerId)
    {
        var mcpServer = await _agentMcpServerRepository.GetAsync(x => x.Id == mcpServerId);

        CheckCallerAgent(mcpServer.AgentId);

        return await GetRefreshedMcpServerAsync(mcpServer);
    }

    [Authorize]
    [RemoteService(IsEnabled = false)]
    [UnitOfWork(isTransactional: false)]
    public async Task<McpServerTestResultDto> TestConnectionAsync(McpServerTestRequestDto input)
    {
        var server = input.Server;
        Agent? agent = null;
        AgentMcpServer? saved = null;

        if (input.AgentId.HasValue)
        {
            agent = await GetManageableAgentAsync(input.AgentId.Value);

            if (server.Id.HasValue)
            {
                saved = await _agentMcpServerRepository.FindAsync(x => x.Id == server.Id.Value && x.AgentId == agent.Id);
            }
        }

        // Stored tokens and status belong to the saved address only.
        if (saved != null && (saved.Endpoint != server.Endpoint || saved.TransportType != server.TransportType))
        {
            saved = null;
        }

        var result = server.TransportType == AgentMcpTransportType.Stdio
            ? await TestStdioAsync(agent, server)
            : await TestHttpAsync(server, saved);

        if (saved != null)
        {
            await SaveTestStatusAsync(saved.Id, server, result);
        }

        return result;
    }

    [Authorize]
    [RemoteService(IsEnabled = false)]
    public async Task<List<McpServerStatusDto>> GetTestStatusesAsync(Guid agentId)
    {
        await GetManageableAgentAsync(agentId);

        var servers = await _agentMcpServerRepository.GetListAsync(x => x.AgentId == agentId);
        var statuses = new List<McpServerStatusDto>();

        foreach (var server in servers)
        {
            if (server.GetProperty<string>(TestStatusPropertyName) is not { Length: > 0 } json)
            {
                continue;
            }

            var status = JsonConvert.DeserializeObject<McpServerStatusDto>(json);

            if (status != null && status.Endpoint == server.Endpoint && status.TransportType == server.TransportType)
            {
                statuses.Add(status);
            }
        }

        return statuses;
    }

    private async Task<Agent> GetManageableAgentAsync(Guid agentId)
    {
        var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        return await _agentRepository.FindAsync(x => x.Id == agentId && (canManageAgents || x.UserId == userId), includeDetails: false)
               ?? throw new EntityNotFoundException(typeof(Agent), agentId);
    }

    private async Task<McpServerTestResultDto> TestStdioAsync(Agent? agent, AgentMcpServerUpsertDto server)
    {
        if (!await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.AgentHostAccess))
        {
            throw new UserFriendlyException(L["AgentStdioMcpHostAccessRequired"]);
        }

        if (agent == null)
        {
            throw new UserFriendlyException(L["McpStdioTestRequiresSavedAgent"]);
        }

        if (agent.UserId != CurrentUser.GetId()
            && !await LazyServiceProvider.LazyGetRequiredService<AgentHostAccessChecker>().IsGrantedForUserAsync(agent.UserId))
        {
            throw new UserFriendlyException(L["AgentOwnerHostAccessRequired"]);
        }

        // Never start the process in this web application: the command belongs to the agent's machine.
        var tester = LazyServiceProvider.LazyGetService<IAgentMcpStdioTester>()
                     ?? throw new UserFriendlyException(L["McpStdioTestUnavailable"]);

        return await tester.TestAsync(agent.Id, new McpStdioTestDto { Name = server.Name, CommandLine = server.Endpoint })
               ?? throw new UserFriendlyException(L["McpStdioTestAgentOffline"]);
    }

    private async Task<McpServerTestResultDto> TestHttpAsync(AgentMcpServerUpsertDto server, AgentMcpServer? saved)
    {
        var headers = McpServerSecrets.MergeHeaders(server, saved)?.Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList() ?? [];
        var secrets = headers.Select(x => x.Value).Where(x => !string.IsNullOrEmpty(x)).ToList();
        secrets.AddRange(secrets.Where(x => x.Contains(' ')).Select(x => x[(x.LastIndexOf(' ') + 1)..]).ToList());

        string? accessToken = null;

        if (saved != null)
        {
            var refreshed = await GetRefreshedMcpServerAsync(saved);
            accessToken = refreshed?.GetProperty<string>("OAuthAccessToken");
        }

        if (!string.IsNullOrEmpty(accessToken))
        {
            secrets.Add(accessToken);
        }

        var handlerFactory = LazyServiceProvider.LazyGetRequiredService<IHttpMessageHandlerFactory>();
        var tester = LazyServiceProvider.LazyGetRequiredService<McpConnectionTester>();

        return await tester.TestAsync(
            () =>
            {
                var additionalHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var header in headers)
                {
                    HttpSecurityValidator.ValidateHeader(header.Name, header.Value);
                    additionalHeaders[header.Name] = header.Value;
                }

                if (!string.IsNullOrEmpty(accessToken))
                {
                    additionalHeaders["Authorization"] = $"Bearer {accessToken}";
                }

                return new HttpClientTransport(
                    new HttpClientTransportOptions
                    {
                        Endpoint = new Uri(server.Endpoint),
                        ConnectionTimeout = TimeSpan.FromSeconds(30),
                        AdditionalHeaders = additionalHeaders
                    },
                    new HttpClient(handlerFactory.CreateHandler("McpClient"), disposeHandler: false) { Timeout = TimeSpan.FromMinutes(1) },
                    ownsHttpClient: true
                );
            },
            AgentMcpTransportType.Http,
            TimeSpan.FromSeconds(30),
            secrets
        );
    }

    private async Task SaveTestStatusAsync(Guid mcpServerId, AgentMcpServerUpsertDto server, McpServerTestResultDto result)
    {
        // A separate unit of work reloads the row, so tokens refreshed during the test are not overwritten.
        using var unitOfWork = UnitOfWorkManager.Begin(requiresNew: true);
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var mcpServer = await _agentMcpServerRepository.FindAsync(mcpServerId);

        if (mcpServer == null)
        {
            return;
        }

        mcpServer.SetProperty(
            TestStatusPropertyName,
            JsonConvert.SerializeObject(
                new McpServerStatusDto
                {
                    McpServerId = mcpServerId,
                    Endpoint = server.Endpoint,
                    TransportType = server.TransportType,
                    Success = result.Success,
                    Error = result.Error,
                    StatusCode = result.StatusCode,
                    ToolCount = result.Tools.Count,
                    CheckedAt = result.CheckedAt
                }
            )
        );

        await _agentMcpServerRepository.UpdateAsync(mcpServer, autoSave: true);
        await unitOfWork.CompleteAsync();
    }

    private async Task<AgentMcpServerDto?> GetRefreshedMcpServerAsync(AgentMcpServer mcpServer)
    {
        var accessToken = mcpServer.GetProperty<string>("OAuthAccessToken");
        var refreshToken = mcpServer.GetProperty<string>("OAuthRefreshToken");
        var expiresAt = mcpServer.GetProperty<DateTime?>("OAuthExpiresAt");
        var tokenEndpoint = mcpServer.GetProperty<string>("OAuthTokenEndpoint");
        var clientId = mcpServer.GetProperty<string>("OAuthClientId");

        if (string.IsNullOrEmpty(accessToken))
        {
            return null;
        }

        var decryptedAccessToken = _stringEncryptionService.Decrypt(accessToken);
        var decryptedRefreshToken = !string.IsNullOrEmpty(refreshToken)
            ? _stringEncryptionService.Decrypt(refreshToken)
            : null;
        var decryptedClientId = !string.IsNullOrEmpty(clientId)
            ? _stringEncryptionService.Decrypt(clientId)
            : null;

        var needsRefresh = !expiresAt.HasValue || expiresAt.Value <= DateTime.UtcNow.AddMinutes(1);

        if (needsRefresh && !string.IsNullOrEmpty(decryptedRefreshToken) && !string.IsNullOrEmpty(tokenEndpoint))
        {
            try
            {
                var client = _httpClientFactory.CreateClient("McpClient");

                var tokenRequest = new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = decryptedRefreshToken
                };

                if (!string.IsNullOrEmpty(decryptedClientId))
                {
                    tokenRequest["client_id"] = decryptedClientId;
                }

                var content = new FormUrlEncodedContent(tokenRequest);
                var response = await client.PostAsync(tokenEndpoint, content);
                response.EnsureSuccessStatusCode();

                var responseContent = await response.Content.ReadAsStringAsync();
                var tokenResponse = JsonConvert.DeserializeObject<JObject>(responseContent);

                if (tokenResponse != null && !string.IsNullOrEmpty(tokenResponse.Value<string>("access_token")))
                {
                    decryptedAccessToken = tokenResponse.Value<string>("access_token")!;
                    decryptedRefreshToken = tokenResponse.Value<string>("refresh_token") ?? decryptedRefreshToken;
                    var expiresIn = tokenResponse.Value<long?>("expires_in");
                    expiresAt = expiresIn.HasValue
                        ? DateTime.UtcNow.AddSeconds(expiresIn.Value)
                        : null;

                    using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

                    mcpServer.SetProperty("OAuthAccessToken", _stringEncryptionService.Encrypt(decryptedAccessToken));

                    if (!string.IsNullOrEmpty(decryptedRefreshToken))
                    {
                        mcpServer.SetProperty("OAuthRefreshToken", _stringEncryptionService.Encrypt(decryptedRefreshToken));
                    }

                    if (expiresAt.HasValue)
                    {
                        mcpServer.SetProperty("OAuthExpiresAt", expiresAt.Value);
                    }

                    await _agentMcpServerRepository.UpdateAsync(mcpServer, autoSave: true);
                }
            }
            catch
            {
                // ignored
            }
        }

        var mcpServerDto = ObjectMapper.Map<AgentMcpServer, AgentMcpServerDto>(mcpServer);

        mcpServerDto.SetProperty("OAuthAccessToken", decryptedAccessToken);

        if (!string.IsNullOrEmpty(decryptedRefreshToken))
        {
            mcpServerDto.SetProperty("OAuthRefreshToken", decryptedRefreshToken);
        }

        if (!string.IsNullOrEmpty(decryptedClientId))
        {
            mcpServerDto.SetProperty("OAuthClientId", decryptedClientId);
        }

        if (expiresAt.HasValue)
        {
            mcpServerDto.SetProperty("OAuthExpiresAt", expiresAt.Value);
        }

        if (!string.IsNullOrEmpty(tokenEndpoint))
        {
            mcpServerDto.SetProperty("OAuthTokenEndpoint", tokenEndpoint);
        }

        return mcpServerDto;
    }
}