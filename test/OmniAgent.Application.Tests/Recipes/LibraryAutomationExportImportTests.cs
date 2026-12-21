using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using Shouldly;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace OmniAgent.Recipes;

public class LibraryAutomationExportImportTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private readonly FakeAutomationAppService _automationAppService = new();

    private class FakeAutomationAppService : IAutomationAppService
    {
        public List<AutomationUpsertDto> Captured { get; } = [];

        public Task<AutomationEditDto> SaveAsync(AutomationSaveDto input)
        {
            Captured.Add(input.Automation);
            return Task.FromResult(new AutomationEditDto { Automation = input.Automation });
        }

        public Task<AutomationPagedListDto> GetPagedListAsync(AutomationListRequestDto input) => throw new NotImplementedException();

        public Task<GridPagedResultDto<NameValueDto<Guid>>> GetTargetAgentSelectListAsync(GridPagedResultRequestDto input) => throw new NotImplementedException();

        public Task<List<AutomationDto>> GetForAgentAsync(Guid agentId) =>
            Task.FromResult(
                new List<AutomationDto>
                {
                    new() { Name = "automation-1", Type = AutomationType.Api, ApiKey = "automation-secret-key" }
                }
            );

        public Task<List<NameValueDto<Guid>>> GetDelegationTargetAgentsAsync() => throw new NotImplementedException();

        public Task<AutomationEditDto> GetForEditAsync(Guid id) => throw new NotImplementedException();

        public Task DeleteAsync(Guid id) => throw new NotImplementedException();

        public Task ApprovePlanAsync(Guid id) => throw new NotImplementedException();

        public Task TriggerManualAutomationAsync(TriggerManualAutomationRequestDto input) => throw new NotImplementedException();

        public Task<PagedListDto<AutomationRunDto>> GetRunsAsync(AutomationRunListRequestDto input) => throw new NotImplementedException();

        public Task<AutomationRunDto> GetRunAsync(Guid id) => throw new NotImplementedException();

        public Task RerunAsync(Guid runId) => throw new NotImplementedException();

        public Task ResumeAsync(Guid runId) => throw new NotImplementedException();

        public Task CancelRunAsync(Guid runId) => throw new NotImplementedException();

        public Task<AutomationGenerateStepsResultDto> GenerateStepsWithAiAsync(AutomationGenerateStepsDto input) => throw new NotImplementedException();
    }

    private class FakeAgentAppService : IAgentAppService
    {
        public AgentDto AgentToReturn { get; set; } = null!;

        public AgentUpsertDto? CapturedUpsert { get; private set; }

        public Task<AgentDto> GetAsync(Guid id)
        {
            return Task.FromResult(AgentToReturn);
        }

        public Task<AgentDto> UpsertAsync(AgentUpsertDto input)
        {
            CapturedUpsert = input;
            return Task.FromResult(new AgentDto { Id = Guid.NewGuid(), Name = input.Name, Version = input.Version });
        }

        public Task<AgentGridPagedResultDto> GetGridPagedListAsync(AgentGridPagedResultRequestDto input) => throw new NotImplementedException();

        public Task<GridPagedResultDto<NameValueDto<Guid>>> GetUserSelectListAsync(GridPagedResultRequestDto input) => throw new NotImplementedException();

        public Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input) => throw new NotImplementedException();

        public Task DeleteAsync(Guid id) => throw new NotImplementedException();

        public Task UpgradeAllAgentVersionsAsync() => throw new NotImplementedException();

        public Task UpgradeAgentVersionAsync(Guid id) => throw new NotImplementedException();

        public Task StartAgentAsync(Guid id) => throw new NotImplementedException();

        public Task StopAgentAsync(Guid id) => throw new NotImplementedException();

        public Task<AgentDto> GetForClientAsync(Guid id) => throw new NotImplementedException();

        public Task<string> GetContainerLogsAsync(Guid id, int tail = 200) => throw new NotImplementedException();

        public Task<string> RegenerateClientTokenAsync(Guid id) => throw new NotImplementedException();
    }

    private LibraryAutomationPublicAppService CreateService(FakeAgentAppService fake)
    {
        var service = new LibraryAutomationPublicAppService(
            null!,
            null!,
            null!,
            null!,
            fake,
            _automationAppService,
            ServiceProvider.GetRequiredService<AgentPluginManager>(),
            ServiceProvider.GetRequiredService<AgentHostAccessChecker>()
        );
        service.LazyServiceProvider = ServiceProvider.GetRequiredService<IAbpLazyServiceProvider>();
        return service;
    }

    private static AgentDto CreateAgentWithSecrets()
    {
        var pluginConfiguration = new AgentPluginConfigurationDictionary
        {
            ["BotToken"] = "telegram-secret-token",
            ["AllowPrivateMessages"] = true
        };

        var mcpServer = new AgentMcpServerDto
        {
            Name = "mcp",
            Endpoint = "https://mcp.example.test",
            Headers = [new NameValueDto("X-Api-Key", "mcp-secret")]
        };
        mcpServer.ExtraProperties["OAuthAccessToken"] = "oauth-access-secret";
        mcpServer.ExtraProperties["OAuthRefreshToken"] = "oauth-refresh-secret";
        mcpServer.ExtraProperties["OAuthClientId"] = "oauth-client-secret";
        mcpServer.ExtraProperties["OAuthExpiresAt"] = DateTime.UtcNow;

        return new AgentDto
        {
            Name = "recipe-agent",
            Version = "latest",
            ModelConfig = new AgentModelConfigDto
            {
                Type = AgentModelProviderIds.OpenAI,
                Model = "gpt-test",
                ApiKey = "model-secret-key",
                ApiSecret = "model-secret",
                ImageApiKey = "image-secret-key",
                EmbeddingApiKey = "embedding-secret-key"
            },
            McpServers = [mcpServer],
            Plugins =
            [
                new AgentPluginDto { PluginName = "Telegram", IsEnabled = true, Configuration = pluginConfiguration }
            ]
        };
    }

    [Fact]
    public async Task Export_Should_Strip_All_Secrets()
    {
        var fake = new FakeAgentAppService { AgentToReturn = CreateAgentWithSecrets() };
        var service = CreateService(fake);

        var recipe = await service.ExportAsync(Guid.NewGuid());

        recipe.Format.ShouldBe(AutomationRecipeDto.RecipeFormat);
        recipe.Agent.Name.ShouldBe("recipe-agent");
        recipe.Agent.ModelConfig.ApiKey.ShouldBeNull();
        recipe.Agent.ModelConfig.ApiSecret.ShouldBeNull();
        recipe.Agent.ModelConfig.ImageApiKey.ShouldBeNull();
        recipe.Agent.ModelConfig.EmbeddingApiKey.ShouldBeNull();
        recipe.Agent.ModelConfig.Model.ShouldBe("gpt-test");
        recipe.Agent.Automations[0].ApiKey.ShouldBeNull();
        recipe.Agent.McpServers[0].Headers![0].Value.ShouldBe(string.Empty);
        recipe.Agent.McpServers[0].ExtraProperties.ShouldBeEmpty();
        recipe.Agent.Plugins[0].Configuration.ContainsKey("BotToken").ShouldBeFalse();
        recipe.Agent.Plugins[0].Configuration.ContainsKey("AllowPrivateMessages").ShouldBeTrue();
    }

    [Fact]
    public async Task Exported_Recipe_Should_Not_Serialize_Secrets_And_Should_Import_Again()
    {
        var fake = new FakeAgentAppService { AgentToReturn = CreateAgentWithSecrets() };
        var service = CreateService(fake);

        var recipe = await service.ExportAsync(Guid.NewGuid());
        var json = JsonConvert.SerializeObject(recipe);

        json.ShouldNotContain("mcp-secret");
        json.ShouldNotContain("oauth-access-secret");
        json.ShouldNotContain("oauth-refresh-secret");
        json.ShouldNotContain("oauth-client-secret");

        await service.ImportAsync(JsonConvert.DeserializeObject<AutomationRecipeDto>(json)!);

        var imported = fake.CapturedUpsert!.McpServers.ShouldHaveSingleItem();
        imported.Name.ShouldBe("mcp");
        imported.Endpoint.ShouldBe("https://mcp.example.test");
        imported.Headers!.ShouldHaveSingleItem().Name.ShouldBe("X-Api-Key");
        imported.Headers![0].Value.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Import_Should_Force_Secrets_Empty_And_Create_Agent()
    {
        var fake = new FakeAgentAppService();
        var service = CreateService(fake);
        var recipe = new AutomationRecipeDto
        {
            Agent = new AgentRecipeDto
            {
                Name = "imported-agent",
                ModelConfig = new AgentModelConfigDto { Model = "gpt-test", ApiKey = "should-be-dropped" },
                Automations = [new AutomationDto { Name = "g1", Type = AutomationType.Api, ApiKey = "should-be-dropped" }]
            }
        };

        var id = await service.ImportAsync(recipe);

        id.ShouldNotBe(Guid.Empty);
        fake.CapturedUpsert!.Name.ShouldBe("imported-agent");
        fake.CapturedUpsert.ModelConfig.ApiKey.ShouldBeNull();
        _automationAppService.Captured[0].ApiKey.ShouldBeNull();
    }

    [Theory]
    [InlineData(McpToolApprovalMode.Always, McpToolApprovalMode.Always)]
    [InlineData(McpToolApprovalMode.Destructive, McpToolApprovalMode.Destructive)]
    [InlineData(McpToolApprovalMode.Never, McpToolApprovalMode.Destructive)]
    public async Task Import_Should_Keep_Stricter_Mcp_Approval_But_Never_Weaken_It(
        McpToolApprovalMode imported,
        McpToolApprovalMode expected)
    {
        var fake = new FakeAgentAppService();
        var service = CreateService(fake);
        var recipe = new AutomationRecipeDto
        {
            Agent = new AgentRecipeDto
            {
                Name = "imported-agent",
                McpServers =
                [
                    new AgentMcpServerDto { Name = "sql", Endpoint = "uvx postgres-mcp", TransportType = AgentMcpTransportType.Stdio, ApprovalMode = imported }
                ]
            }
        };

        await service.ImportAsync(recipe);

        fake.CapturedUpsert!.McpServers.Single().ApprovalMode.ShouldBe(expected);
    }

    [Fact]
    public async Task Import_Should_Read_Offsetless_Automation_Dates_As_Utc()
    {
        var fake = new FakeAgentAppService();
        var service = CreateService(fake);
        var startDate = new DateTime(2026, 12, 18, 9, 0, 0);
        var recipe = new AutomationRecipeDto
        {
            Agent = new AgentRecipeDto
            {
                Name = "dated-agent",
                Automations = [new AutomationDto { Name = "g1", Type = AutomationType.Scheduled, StartDate = startDate }]
            }
        };

        await service.ImportAsync(recipe);

        var imported = _automationAppService.Captured[0];
        imported.StartDate.ShouldBe(startDate);
        imported.StartDate!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        imported.EndDate.ShouldBeNull();
    }

    [Fact]
    public async Task Import_Should_Reject_Invalid_Recipes()
    {
        var service = CreateService(new FakeAgentAppService());

        await Should.ThrowAsync<UserFriendlyException>(
            async () => await service.ImportAsync(new AutomationRecipeDto { Format = "Other.Format" })
        );

        await Should.ThrowAsync<UserFriendlyException>(
            async () => await service.ImportAsync(new AutomationRecipeDto { Version = 999 })
        );
    }
}