using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using NSubstitute;
using OmniAgent.Services;
using OmniAgent.Agents;
using OmniAgent.Hubs;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace OmniAgent.Controllers;

public class IntegrationControllerTests
{
    private const string ApiKey = "s3cr3t";
    private const string ConnectionId = "agent-connection";

    private readonly List<Automation> _automations = [];

    private readonly Dictionary<Guid, Guid> _automationTargets = [];
    private readonly List<AutomationRunStartInput> _startedRuns = [];
    private readonly Dictionary<Guid, AutomationRun> _runs = [];
    private readonly AgentConnectionManager _connectionManager = new();
    private readonly IDistributedCache<string> _authCache = Substitute.For<IDistributedCache<string>>();
    private readonly IAbpDistributedLock _distributedLock = Substitute.For<IAbpDistributedLock>();
    private readonly IAutomationRunStarter _runStarter = Substitute.For<IAutomationRunStarter>();
    private readonly IAutomationRunWaiter _runWaiter = Substitute.For<IAutomationRunWaiter>();
    private readonly DefaultHttpContext _httpContext = new();
    private readonly IntegrationController _controller;

    public IntegrationControllerTests()
    {
        var repository = Substitute.For<IRepository<Automation, Guid>>();
        repository.FindAsync(Arg.Any<Expression<Func<Automation, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_automations.AsQueryable().FirstOrDefault(call.Arg<Expression<Func<Automation, bool>>>())));

        _authCache.GetAsync(Arg.Any<string>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns((string?) null);

        _runStarter
            .StartAsync(Arg.Any<AutomationRunStartInput>())
            .Returns(
                call =>
                {
                    var input = call.Arg<AutomationRunStartInput>();
                    _startedRuns.Add(input);
                    var run = CreateCompletedRun(input);
                    _runs[run.Id] = run;

                    return Task.FromResult<AutomationRun?>(run);
                }
            );

        _runWaiter
            .WaitAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<Func<CancellationToken, Task>?>()
            )
            .Returns(
                call => Task.FromResult(call.Arg<IReadOnlyCollection<Guid>>().Select(id => _runs[id]).ToList())
            );

        _controller = new IntegrationController(
            repository,
            _connectionManager,
            _runStarter,
            _runWaiter,
            _authCache,
            Substitute.For<IHttpClientFactory>(),
            _distributedLock,
            new ApiAutomationRateLimiter()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = _httpContext }
        };
    }

    private static AutomationRun CreateCompletedRun(AutomationRunStartInput input)
    {
        var run = new AutomationRun(input.RunId ?? Guid.NewGuid())
        {
            AutomationId = input.Automation!.Id,
            OwnerUserId = input.Automation.UserId,
            AutomationName = input.Automation.Name,
            TriggerType = input.TriggerType,
            Status = AutomationRunStatus.Completed,
            StartTime = DateTime.UtcNow,
            EndTime = DateTime.UtcNow,
            DeadlineUtc = DateTime.UtcNow.AddHours(1)
        };

        run.Steps.Add(
            new AutomationStepRun(Guid.NewGuid())
            {
                AutomationRunId = run.Id,
                Order = 1,
                Name = "Hook",
                AgentRunId = Guid.NewGuid(),
                Status = AutomationStepStatus.Completed,
                Result = "done",
                Step = input.Automation.Steps[0]
            }
        );

        return run;
    }

    [Theory]
    [InlineData(null, "state")]
    [InlineData("code", null)]
    [InlineData("", "state")]
    [InlineData("code", "")]
    public async Task Spotify_callback_should_reject_missing_code_or_state(string? code, string? state)
    {
        (await _controller.SpotifyAuth(code!, state!)).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Spotify_callback_should_reject_an_unknown_state()
    {
        (await _controller.SpotifyAuth("code", "3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43")).ShouldBeOfType<BadRequestObjectResult>();

        await _authCache.DidNotReceiveWithAnyArgs().SetAsync(default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task Callbacks_should_reject_a_state_that_is_not_a_generated_guid()
    {
        (await _controller.SpotifyAuth("code", "client-1")).ShouldBeOfType<BadRequestObjectResult>();
        (await _controller.YoutubeAuth("code", "-1")).ShouldBeOfType<BadRequestObjectResult>();

        await _authCache.DidNotReceiveWithAnyArgs().SetAsync(default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task Spotify_callback_should_hand_the_code_to_the_waiting_client_once()
    {
        _authCache.GetAsync("SpotifyOAuth:3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43", Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns("client-1");

        (await _controller.SpotifyAuth("code", "3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43")).ShouldBeOfType<OkObjectResult>();

        await _authCache.Received(1).RemoveAsync("SpotifyOAuth:3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43", Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _authCache.Received(1).SetAsync(
            "SpotifyOAuth:3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43:client-1",
            "code",
            Arg.Is<DistributedCacheEntryOptions>(x => x.AbsoluteExpirationRelativeToNow == TimeSpan.FromMinutes(30)),
            Arg.Any<bool?>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Youtube_callback_should_reject_an_unknown_state_and_store_the_code_for_a_known_one()
    {
        (await _controller.YoutubeAuth("code", "3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43")).ShouldBeOfType<BadRequestObjectResult>();

        _authCache.GetAsync("YoutubeOAuth:3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43", Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns("client-1");

        (await _controller.YoutubeAuth("code", "3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43")).ShouldBeOfType<OkObjectResult>();

        await _authCache.Received(1).SetAsync(
            "YoutubeOAuth:3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43:client-1",
            "code",
            Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<bool?>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Mcp_callback_should_reject_an_unknown_state()
    {
        (await _controller.McpAuth("code", "3f2c9d1e-6a47-4b8e-9c15-2d7e0a1b5f43")).ShouldBeOfType<BadRequestObjectResult>();
        (await _controller.McpAuth("", "state")).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Api_trigger_should_reject_more_than_fifty_parameters()
    {
        var parameters = Enumerable.Range(0, 51).ToDictionary(x => $"key{x}", x => "value");

        (await _controller.TriggerApiAutomationAsync(Guid.NewGuid(), parameters)).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Theory]
    [InlineData("1abc")]
    [InlineData("with-dash")]
    [InlineData("with space")]
    [InlineData("")]
    public async Task Api_trigger_should_reject_invalid_parameter_keys(string key)
    {
        var parameters = new Dictionary<string, string> { [key] = "value" };

        (await _controller.TriggerApiAutomationAsync(Guid.NewGuid(), parameters)).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Api_trigger_should_reject_overlong_keys_and_values()
    {
        var longKey = new Dictionary<string, string> { [new string('a', 101)] = "value" };
        var longValue = new Dictionary<string, string> { ["key"] = new string('a', 2001) };

        (await _controller.TriggerApiAutomationAsync(Guid.NewGuid(), longKey)).ShouldBeOfType<BadRequestObjectResult>();
        (await _controller.TriggerApiAutomationAsync(Guid.NewGuid(), longValue)).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Api_trigger_should_not_reveal_unknown_inactive_or_non_api_automations()
    {
        var inactive = AddAutomation(isActive: false);
        var manual = AddAutomation(type: AutomationType.Manual);
        _httpContext.Request.Headers["X-API-Key"] = ApiKey;

        (await _controller.TriggerApiAutomationAsync(Guid.NewGuid())).ShouldBeOfType<UnauthorizedObjectResult>();
        (await _controller.TriggerApiAutomationAsync(inactive.Id)).ShouldBeOfType<UnauthorizedObjectResult>();
        (await _controller.TriggerApiAutomationAsync(manual.Id)).ShouldBeOfType<UnauthorizedObjectResult>();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(ApiKey, null)]
    [InlineData(ApiKey, "wrong")]
    [InlineData(ApiKey, "S3CR3T")]
    [InlineData(null, "anything")]
    [InlineData("", "")]
    public async Task Api_trigger_should_require_the_matching_api_key(string? configuredKey, string? sentKey)
    {
        var automation = AddAutomation(apiKey: configuredKey);
        ConnectAgent(automation);

        if (sentKey != null)
        {
            _httpContext.Request.Headers["X-API-Key"] = sentKey;
        }

        (await _controller.TriggerApiAutomationAsync(automation.Id)).ShouldBeOfType<UnauthorizedObjectResult>();

        await _runStarter.DidNotReceive().StartAsync(Arg.Any<AutomationRunStartInput>());
    }

    [Fact]
    public async Task Api_trigger_should_report_an_offline_agent()
    {
        var automation = AddAutomation();
        _httpContext.Request.Headers["X-API-Key"] = ApiKey;

        var result = await _controller.TriggerApiAutomationAsync(automation.Id);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(503);
    }

    [Fact]
    public async Task Api_trigger_should_pass_normalized_parameters_to_the_connected_agent()
    {
        var automation = AddAutomation();
        ConnectAgent(automation);
        _httpContext.Request.Headers["X-API-Key"] = ApiKey;

        var result = await _controller.TriggerApiAutomationAsync(
            automation.Id,
            new Dictionary<string, string> { ["user_name"] = "bob" }
        );

        result.ShouldBeOfType<OkObjectResult>();
        var started = _startedRuns.ShouldHaveSingleItem();
        started.Automation!.Id.ShouldBe(automation.Id);
        started.TriggerParameters.ShouldBe(new Dictionary<string, string?> { ["UserName"] = "bob" });
    }

    [Fact]
    public async Task Webhook_should_reject_a_payload_over_one_megabyte()
    {
        var automation = AddAutomation();
        SetBody(new byte[1_000_001]);

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Webhook_should_not_find_an_inactive_automation()
    {
        var automation = AddAutomation(isActive: false);
        SetBody("{}"u8.ToArray());

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<NotFoundObjectResult>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Webhook_should_refuse_an_automation_without_a_configured_key(string? configuredKey)
    {
        var automation = AddAutomation(apiKey: configuredKey);
        var payload = "{}"u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-API-Key"] = string.Empty;
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign(ApiKey, payload);

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Webhook_should_refuse_a_wrong_signature_and_token()
    {
        var automation = AddAutomation();
        var payload = "{}"u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign("another-key", payload);
        _httpContext.Request.Headers["X-Gitlab-Token"] = "wrong";

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task Webhook_with_a_token_should_run_without_replay_protection()
    {
        var automation = AddAutomation();
        ConnectAgent(automation);
        SetBody("""{"event":"push"}"""u8.ToArray());
        _httpContext.Request.Headers["X-Gitlab-Token"] = ApiKey;

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<OkObjectResult>();
        SetBody("""{"event":"push"}"""u8.ToArray());
        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<OkObjectResult>();

        await _distributedLock.DidNotReceiveWithAnyArgs().TryAcquireAsync(default!, default, default);
    }

    [Fact]
    public async Task Signed_webhook_should_run_once_and_remember_the_delivery()
    {
        var automation = AddAutomation();
        ConnectAgent(automation);
        var payload = """{"event":"push","count":3}"""u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign(ApiKey, payload);
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<OkObjectResult>();

        var replayKey = ReplayKey(automation, payload);
        await _authCache.Received(1).SetAsync(
            replayKey,
            "1",
            Arg.Is<DistributedCacheEntryOptions>(x => x.AbsoluteExpirationRelativeToNow == TimeSpan.FromHours(1)),
            Arg.Any<bool?>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>()
        );
        await _authCache.DidNotReceive().RemoveAsync(replayKey, Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        _startedRuns.ShouldHaveSingleItem()
            .TriggerParameters
            .ShouldBe(new Dictionary<string, string?> { ["Event"] = "push", ["Count"] = "3" });
    }

    [Fact]
    public async Task Signed_webhook_should_reject_an_already_processed_delivery()
    {
        var automation = AddAutomation();
        ConnectAgent(automation);
        var payload = "{}"u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign(ApiKey, payload);
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());
        _authCache.GetAsync(ReplayKey(automation, payload), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns("1");

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<ConflictObjectResult>();

        await _runStarter.DidNotReceive().StartAsync(Arg.Any<AutomationRunStartInput>());
    }

    [Fact]
    public async Task Signed_webhook_should_conflict_when_the_delivery_lock_is_held()
    {
        var automation = AddAutomation();
        ConnectAgent(automation);
        var payload = "{}"u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign(ApiKey, payload);
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((IAbpDistributedLockHandle?) null);

        (await _controller.TriggerWebhookAutomationAsync(automation.Id)).ShouldBeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task Failed_signed_delivery_should_stay_retryable()
    {
        var automation = AddAutomation();
        var payload = "{}"u8.ToArray();
        SetBody(payload);
        _httpContext.Request.Headers["X-Hub-Signature-256"] = Sign(ApiKey, payload);
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());

        var result = await _controller.TriggerWebhookAutomationAsync(automation.Id);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(503);
        await _authCache.Received(1).RemoveAsync(
            ReplayKey(automation, payload),
            Arg.Any<bool?>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>()
        );
    }

    private Automation AddAutomation(string? apiKey = ApiKey, AutomationType type = AutomationType.Api, bool isActive = true)
    {
        var targetAgentId = Guid.NewGuid();
        var automation = new Automation(Guid.NewGuid())
        {
            Name = "Hook",
            Description = "Hook",
            Type = type,
            IsActive = isActive,
            ApiKey = apiKey,
            Steps = [new AutomationStep { Order = 1, Name = "Hook", TargetAgentId = targetAgentId }]
        };
        _automations.Add(automation);
        _automationTargets[automation.Id] = targetAgentId;

        return automation;
    }

    private void ConnectAgent(Automation automation) => _connectionManager.AddConnection(ConnectionId, _automationTargets[automation.Id]);

    private void SetBody(byte[] payload) => _httpContext.Request.Body = new MemoryStream(payload);

    private static string Sign(string key, byte[] payload) => $"sha256={WebhookSignatureValidator.ComputeHmacSha256Hex(key, payload)}";

    private static string ReplayKey(Automation automation, byte[] payload) =>
        $"webhook:{automation.Id}:{WebhookSignatureValidator.ComputeHmacSha256Hex(ApiKey, payload)}";
}