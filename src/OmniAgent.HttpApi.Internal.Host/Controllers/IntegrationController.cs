using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using OmniAgent.Services;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Localization;

namespace OmniAgent.Controllers;

[Route("api/integration")]
[RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
public class IntegrationController : OmniAgentController
{
    private readonly IRepository<Automation, Guid> _agentAutomationRepository;
    private readonly AgentConnectionManager _connectionManager;
    private readonly IAutomationRunStarter _runStarter;
    private readonly IAutomationRunWaiter _runWaiter;
    private readonly IDistributedCache<string> _authCache;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly ApiAutomationRateLimiter _apiAutomationRateLimiter;

    public IntegrationController(
        IRepository<Automation, Guid> agentAutomationRepository,
        AgentConnectionManager connectionManager,
        IAutomationRunStarter runStarter,
        IAutomationRunWaiter runWaiter,
        IDistributedCache<string> authCache,
        IHttpClientFactory httpClientFactory,
        IAbpDistributedLock distributedLock,
        ApiAutomationRateLimiter apiAutomationRateLimiter)
    {
        _distributedLock = distributedLock;
        _apiAutomationRateLimiter = apiAutomationRateLimiter;
        _agentAutomationRepository = agentAutomationRepository;
        _connectionManager = connectionManager;
        _runStarter = runStarter;
        _runWaiter = runWaiter;
        _authCache = authCache;
        _httpClientFactory = httpClientFactory;
    }

    [Route("spotify/auth")]
    [HttpGet]
    public Task<IActionResult> SpotifyAuth(string code, string state) => AcceptOAuthCodeAsync("SpotifyOAuth", code, state);

    [Route("youtube/auth")]
    [HttpGet]
    public Task<IActionResult> YoutubeAuth(string code, string state) => AcceptOAuthCodeAsync("YoutubeOAuth", code, state);

    [Route("mcp/auth")]
    [HttpGet]
    public async Task<IActionResult> McpAuth(string code, string state)
    {
        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
        {
            return BadRequest("Invalid request");
        }

        var dataJson = await _authCache.GetAsync($"McpOAuth:{state}");
        if (string.IsNullOrEmpty(dataJson))
        {
            return BadRequest("Invalid request");
        }

        var data = JsonConvert.DeserializeObject<JObject>(dataJson);

        if (data == null)
        {
            return BadRequest("Invalid request");
        }

        var client = _httpClientFactory.CreateClient("AgentHttpPlugin");

        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = data.Value<string>("redirectUri") ?? "",
            ["client_id"] = data.Value<string>("clientId") ?? "",
            ["code_verifier"] = data.Value<string>("codeVerifier") ?? ""
        };

        try
        {
            var content = new FormUrlEncodedContent(tokenRequest);
            var response = await client.PostAsync(data.Value<string>("tokenEndpoint") ?? "", content);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var tokenResponse = JsonConvert.DeserializeObject<JObject>(responseContent);

            if (tokenResponse != null && !string.IsNullOrEmpty(tokenResponse.Value<string>("access_token")))
            {
                var tokensToCache = new JObject
                {
                    ["access_token"] = tokenResponse.Value<string>("access_token"),
                    ["refresh_token"] = tokenResponse.Value<string>("refresh_token"),
                    ["expires_in"] = tokenResponse.Value<long?>("expires_in")
                };

                await _authCache.SetAsync(
                    $"McpOAuth:{state}:tokens",
                    JsonConvert.SerializeObject(tokensToCache),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
                    }
                );
            }
            else
            {
                throw new Exception("Access token not found in response");
            }
        }
        catch
        {
            return BadRequest("Failed to retrieve access token");
        }

        return Ok("Authorization successful. You can close this window.");
    }

    [Route("agent/execute/{automationId:guid}")]
    [HttpPost]
    [RequestSizeLimit(131_072)]
    public async Task<IActionResult> TriggerApiAutomationAsync(
        [FromRoute] Guid automationId,
        [FromBody] Dictionary<string, string>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        if (parameters != null)
        {
            if (parameters.Count > 50)
            {
                return BadRequest(new { success = false, error = "Too many parameters (max 50)" });
            }

            var transformedParameters = new Dictionary<string, string>();
            foreach (var kvp in parameters)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || kvp.Key.Length > 100 ||
                    !Regex.IsMatch(kvp.Key, "^[a-zA-Z][a-zA-Z0-9_]*$"))
                {
                    return BadRequest(new { success = false, error = $"Invalid parameter key: {kvp.Key}" });
                }

                if (!string.IsNullOrEmpty(kvp.Value) && kvp.Value.Length > 2000)
                {
                    return BadRequest(new { success = false, error = $"Parameter value too long for key: {kvp.Key} (max 2000 chars)" });
                }

                using (CultureHelper.Use(CultureInfo.InvariantCulture))
                {
                    transformedParameters[kvp.Key.Underscore().Pascalize()] = kvp.Value;
                }
            }

            parameters = transformedParameters;
        }

        var automation = await _agentAutomationRepository.FindAsync(
            g => g.Id == automationId && g.Type == AutomationType.Api && g.IsActive
        );

        if (!WebhookSignatureValidator.IsValidToken(automation?.ApiKey, Request.Headers["X-API-Key"].ToString()))
        {
            return Unauthorized(new { success = false, error = "Invalid or unconfigured API key" });
        }

        if (!_apiAutomationRateLimiter.TryAcquire(automationId))
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, error = "Too many requests" });
        }

        return await InvokeApiAutomationAsync(automation!, parameters, cancellationToken);
    }

    [Route("webhook/{automationId:guid}")]
    [HttpPost]
    public async Task<IActionResult> TriggerWebhookAutomationAsync(
        [FromRoute] Guid automationId,
        CancellationToken cancellationToken = default)
    {
        const int maxPayloadBytes = 1_000_000;
        using var bodyStream = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (bodyStream.Length + read > maxPayloadBytes)
            {
                return BadRequest(new { success = false, error = "Payload too large (max 1 MB)" });
            }

            await bodyStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        var payload = bodyStream.ToArray();

        var automation = await _agentAutomationRepository.FindAsync(
            g => g.Id == automationId && g.Type == AutomationType.Api && g.IsActive
        );

        if (automation == null)
        {
            return NotFound(new { success = false, error = "Agent automation not found or not active" });
        }

        var isAuthorized = !string.IsNullOrWhiteSpace(automation.ApiKey) &&
                           (WebhookSignatureValidator.IsValidHubSignature(automation.ApiKey, payload, Request.Headers["X-Hub-Signature-256"].ToString()) ||
                            WebhookSignatureValidator.IsValidToken(automation.ApiKey, Request.Headers["X-Gitlab-Token"].ToString()) ||
                            WebhookSignatureValidator.IsValidToken(automation.ApiKey, Request.Headers["X-API-Key"].ToString()));

        if (!isAuthorized)
        {
            return Unauthorized(new { success = false, error = "Invalid webhook signature or token" });
        }

        var signature = Request.Headers["X-Hub-Signature-256"].ToString();
        if (!WebhookSignatureValidator.IsValidHubSignature(automation.ApiKey!, payload, signature))
        {
            return await InvokeApiAutomationAsync(automation, FlattenPayload(payload), cancellationToken);
        }

        var replayKey = $"webhook:{automation.Id}:{WebhookSignatureValidator.ComputeHmacSha256Hex(automation.ApiKey!, payload)}";

        await using (var handle = await _distributedLock.TryAcquireAsync(replayKey, cancellationToken: cancellationToken))
        {
            if (handle == null || await _authCache.GetAsync(replayKey, token: cancellationToken) != null)
            {
                return Conflict(new { success = false, error = "This signed delivery was already processed" });
            }

            await _authCache.SetAsync(
                replayKey,
                "1",
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1) },
                token: cancellationToken
            );
        }

        var processed = false;
        try
        {
            var result = await InvokeApiAutomationAsync(automation, FlattenPayload(payload), cancellationToken);
            processed = result is OkObjectResult;
            return result;
        }
        finally
        {
            // A failed delivery must stay retryable.
            if (!processed)
            {
                await _authCache.RemoveAsync(replayKey, token: CancellationToken.None);
            }
        }
    }

    private async Task<IActionResult> AcceptOAuthCodeAsync(string keyPrefix, string code, string state)
    {
        // Only generated states are accepted, so a callback can never address the "state:clientId" code entries.
        if (string.IsNullOrEmpty(code) || !Guid.TryParse(state, out _))
        {
            return BadRequest("Invalid request");
        }

        var clientId = await _authCache.GetAsync($"{keyPrefix}:{state}");

        if (string.IsNullOrEmpty(clientId))
        {
            return BadRequest("Invalid request");
        }

        await _authCache.RemoveAsync($"{keyPrefix}:{state}");

        await _authCache.SetAsync(
            $"{keyPrefix}:{state}:{clientId}",
            code,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
            }
        );

        return Ok("Authorization successful. You can close this window.");
    }

    private async Task<IActionResult> InvokeApiAutomationAsync(
        Automation automation,
        Dictionary<string, string>? parameters,
        CancellationToken cancellationToken)
    {
        var targetAgentId = automation.GetTargetAgentIds().FirstOrDefault();

        if (targetAgentId == Guid.Empty)
        {
            return StatusCode(503, new { success = false, error = "Agent is not connected" });
        }

        var connectionId = _connectionManager.GetConnectionId(targetAgentId);
        if (connectionId == null)
        {
            return StatusCode(503, new { success = false, error = "Agent is not connected" });
        }

        var run = await _runStarter.StartAsync(
            new AutomationRunStartInput
            {
                Automation = automation,
                TriggerType = AutomationType.Api,
                TriggerParameters = parameters?.ToDictionary(x => x.Key, x => (string?) x.Value) ?? [],
                CapacityPolicy = RunCapacityPolicy.Counted
            }
        );

        if (run == null)
        {
            return StatusCode(503, new { success = false, error = "The automation could not be started" });
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(TimeSpan.FromMinutes(5));

        List<AutomationRun> finished;

        try
        {
            finished = await _runWaiter.WaitAsync([run.Id], TimeSpan.FromMinutes(5), timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { success = false, error = "The agent did not respond in time" });
        }

        var stored = finished.SingleOrDefault(x => x.Id == run.Id);

        if (stored == null)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { success = false, error = "The agent did not respond in time" });
        }

        return Ok(CreateApiResult(stored));
    }

    private static Dictionary<string, object?> CreateApiResult(AutomationRun run)
    {
        var success = run.Status == AutomationRunStatus.Completed;
        var lastStep = run.Steps
            .OrderBy(x => x.Order)
            .LastOrDefault(x => x.Status is AutomationStepStatus.Completed or AutomationStepStatus.Skipped && !string.IsNullOrWhiteSpace(x.Result));

        return new Dictionary<string, object?>
        {
            ["success"] = success,
            ["result"] = success ? lastStep?.Result : null,
            ["error"] = success ? null : run.ErrorMessage
        };
    }

    private static Dictionary<string, string>? FlattenPayload(byte[] payload)
    {
        if (payload.Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var parameters = new Dictionary<string, string>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (parameters.Count >= 50)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(property.Name) || property.Name.Length > 100 ||
                    !Regex.IsMatch(property.Name, "^[a-zA-Z][a-zA-Z0-9_]*$"))
                {
                    continue;
                }

                var value = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString() ?? string.Empty,
                    JsonValueKind.Null => string.Empty,
                    _ => property.Value.GetRawText()
                };

                if (value.Length > 2000)
                {
                    value = value[..2000];
                }

                using (CultureHelper.Use(CultureInfo.InvariantCulture))
                {
                    parameters[property.Name.Underscore().Pascalize()] = value;
                }
            }

            return parameters.Count > 0 ? parameters : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}