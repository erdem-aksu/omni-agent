using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using MudBlazor;
using MudBlazor.Extensions;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Plugins.Providers;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Localization;
using Shouldly;
using Volo.Abp.AspNetCore.Components.ExceptionHandling;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public class AutomationUpsertEditorTests : AutomationComponentTestBase
{
    private readonly Guid _automationId = Guid.NewGuid();
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _targetAgentId = Guid.NewGuid();
    private readonly RecordingUserExceptionInformer _userExceptionInformer = new();
    private readonly AutomationEditDto _edit;
    private readonly AgentUpsertDto _agent;

    public AutomationUpsertEditorTests()
    {
        ((IServiceCollection) Services).AddSingleton<IAbpLazyServiceProvider>(sp => new AbpLazyServiceProvider(sp));
        ((IServiceCollection) Services).AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        ((IServiceCollection) Services).AddSingleton<IStringLocalizer<OmniAgentResource>>(new TestStringLocalizer<OmniAgentResource>());
        ((IServiceCollection) Services).AddSingleton<IUserExceptionInformer>(_userExceptionInformer);

        var mapper = Substitute.For<IObjectMapper>();
        _agent = new AgentUpsertDto { Id = _agentId, Name = "Parent" };
        mapper.Map<AgentDto, AgentUpsertDto>(Arg.Any<AgentDto>()).Returns(_agent);
        ((IServiceCollection) Services).AddSingleton(mapper);

        var runService = Substitute.For<IAgentRunAppService>();
        runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(new PagedListDto<AgentRunDto>());
        ((IServiceCollection) Services).AddSingleton(runService);

        var automationService = Substitute.For<IAutomationAppService>();
        _edit = new AutomationEditDto
        {
            Automation = new AutomationUpsertDto
            {
                Id = _automationId,
                Name = "Delegating automation",
                Description = "Delegates.",
                Steps =
                [
                    new AutomationStepUpsertDto
                    {
                        Order = 1,
                        TargetAgentId = _agentId,
                        Name = "Delegate",
                        Description = "Do it",
                        ExecutionType = AutomationStepExecutionType.DelegateToAgent,
                        Parameters =
                        [
                            new AutomationStepParameterDto
                            {
                                Name = AutomationStepParameterNames.DelegateTargetAgentId,
                                Value = _targetAgentId.ToString()
                            }
                        ]
                    }
                ]
            }
        };
        automationService.GetForEditAsync(_automationId).Returns(_edit);
        automationService.GetDelegationTargetAgentsAsync()
            .Returns([new NameValueDto<Guid>("Target agent", _targetAgentId)]);
        automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(new PagedListDto<AutomationRunDto>());
        ((IServiceCollection) Services).AddSingleton(automationService);

        var agentService = Substitute.For<IAgentAppService>();
        agentService.GetAsync(_agentId)
            .Returns(new AgentDto { Id = _agentId, Name = "Parent", ModelConfig = new AgentModelConfigDto() });
        ((IServiceCollection) Services).AddSingleton(agentService);

        var modelService = Substitute.For<IAgentModelAppService>();
        modelService.AvailableFunctionsAsync(Arg.Any<AgentAvailableFunctionsRequestDto>()).Returns([]);
        ((IServiceCollection) Services).AddSingleton(modelService);

        var tokenProvider = Substitute.For<IAgentPromptTokenProvider>();
        tokenProvider.GetListOfAllowedTokensForAutomation().Returns([]);
        ((IServiceCollection) Services).AddSingleton(tokenProvider);

        ((IServiceCollection) Services).AddSingleton(Substitute.For<IValidator<AutomationUpsertDto>>());
        var pluginOptions = new AgentPluginOptions();
        pluginOptions.DefinitionProviders.Add<AgentWebChatPluginDefinitionProvider>();
        pluginOptions.DefinitionProviders.Add<AgentMessagingPluginDefinitionProvider>();
        ((IServiceCollection) Services).AddSingleton(
            new AgentPluginManager(
                Options.Create(pluginOptions),
                new ServiceCollection()
                    .AddTransient<AgentWebChatPluginDefinitionProvider>()
                    .AddTransient<AgentMessagingPluginDefinitionProvider>()
                    .BuildServiceProvider(),
                Substitute.For<IStringEncryptionService>()
            )
        );
    }

    [Fact]
    public void Agent_step_should_show_the_target_agent_picker()
    {
        var cut = RenderEditor();

        cut.FindComponents<VirtualizedAutocomplete<NameValueDto<Guid>>>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Delegate_step_should_show_the_target_agent_picker()
    {
        var cut = RenderEditor();

        cut.Markup.ShouldContain("DelegateTargetAgent");
        cut.FindComponents<MudSelect<Guid?>>().Single().Instance.GetState(x => x.Value).ShouldBe(_targetAgentId);
    }

    [Fact]
    public void Delegate_step_type_should_be_selectable()
    {
        var cut = RenderEditor();

        cut.FindAll("button")
            .Any(x => x.TextContent.Contains("Delegate", StringComparison.OrdinalIgnoreCase))
            .ShouldBeTrue();
    }

    [Fact]
    public void Compensate_error_policy_should_show_the_compensation_step_picker()
    {
        var cut = RenderEditor();

        var policyButtons = cut.FindAll("[role=radiogroup]")
            .Single(x => x.GetAttribute("aria-label") == "StepErrorPolicy")
            .QuerySelectorAll("button");
        policyButtons[(int) AutomationStepErrorPolicy.Compensate].Click();

        cut.FindComponents<MudSelect<int?>>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Wait_step_type_should_show_the_wait_settings()
    {
        var cut = RenderEditor();

        var typeButtons = cut.FindAll("[role=radiogroup]")
            .Single(x => x.GetAttribute("aria-label") == "StepExecutionType")
            .QuerySelectorAll("button");
        typeButtons[(int) AutomationStepExecutionType.Wait].Click();

        cut.Markup.ShouldContain("StepWaitSeconds");
        cut.Markup.ShouldContain("StepWaitUntilCondition");
    }

    [Fact]
    public void Step_editor_should_offer_the_loop_toggle()
    {
        var cut = RenderEditor();

        cut.Markup.ShouldContain("StepIsLoop");
    }

    [Fact]
    public async Task Chat_messages_should_not_be_offered_as_a_trigger()
    {
        _edit.Automation.Type = AutomationType.EventTriggered;
        _agent.Plugins =
        [
            new AgentPluginUpsertDto { PluginName = "WebChat", IsEnabled = true },
            new AgentPluginUpsertDto { PluginName = "AgentMessaging", IsEnabled = true }
        ];

        var cut = RenderEditor();
        var search = cut.FindComponents<MudAutocomplete<string>>()
            .Select(x => x.Instance.SearchFunc)
            .First(x => x?.Method.Name == "SearchTriggerEvents")!;
        var offered = (await search(null, CancellationToken.None)!).ToList();

        offered.ShouldContain("AgentTaskReceived");
        offered.ShouldNotContain("ChatMessageReceived");
    }

    private IRenderedComponent<AutomationUpsert> RenderEditor()
    {
        var cut = Render<AutomationUpsert>(parameters => parameters.Add(p => p.Id, _automationId));

        if (_userExceptionInformer.Exception is { } exception)
        {
            throw exception;
        }

        return cut;
    }

    private sealed class RecordingUserExceptionInformer : IUserExceptionInformer
    {
        public Exception? Exception { get; private set; }

        public void Inform(UserExceptionInformerContext context) => Exception = context.Exception;

        public Task InformAsync(UserExceptionInformerContext context)
        {
            Exception = context.Exception;

            return Task.CompletedTask;
        }
    }
}