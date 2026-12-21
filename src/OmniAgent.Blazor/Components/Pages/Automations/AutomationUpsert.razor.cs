using System;
using CronExpressionDescriptor;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Humanizer;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Clock;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Helpers;
using OmniAgent.Localization;
using Volo.Abp.Localization;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AutomationUpsert
{
    [Inject]
    private IConfiguration Configuration { get; set; } = null!;

    [Inject]
    private IValidator<AutomationUpsertDto> Validator { get; set; } = null!;

    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    [Inject]
    private IAgentModelAppService AgentModelAppService { get; set; } = null!;

    [Inject]
    private AgentPluginManager AgentPluginManager { get; set; } = null!;

    [Inject]
    private IAgentPromptTokenProvider IAgentPromptTokenProvider { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    [SupplyParameterFromQuery(Name = "agentId")]
    public Guid? QueryAgentId { get; set; }

    private AutomationUpsertDto EditingEntity { get; set; } = new();

    private AgentUpsertDto Agent { get; set; } = new();

    private bool HasTargetAgents { get; set; }

    private Guid? DefaultTargetAgentId { get; set; }

    private bool IsSystem { get; set; }

    private bool IsLoading { get; set; } = true;

    private bool IsSaving { get; set; }

    private bool ShowSettings { get; set; } = true;

    private FluentValidator<AutomationUpsertDto> ValidatorRef { get; set; } = null!;

    private List<AgentFunctionDto> AvailableFunctions { get; set; } = [];

    private Dictionary<Guid, List<AgentFunctionDto>> FunctionsByAgent { get; } = [];

    private Dictionary<Guid, string> TargetAgentNames { get; } = [];

    private List<AgentPluginEventDefinition> AvailableEvents { get; set; } = [];

    private bool IsGeneratingSteps { get; set; }

    private bool ShowAllowedTokens { get; set; }

    private string[] UniversalAutomationTokens { get; set; } = [];

    private List<NameValueDto<Guid>> DelegationTargets { get; set; } = [];

    private bool _delegationTargetsLoaded;

    private const long MaxFileLength = 5242880; // 5MB

    private static readonly (AutomationType Type, string HintKey)[] TriggerOptions =
    [
        (AutomationType.Manual, "TriggerHintManual"),
        (AutomationType.Scheduled, "TriggerHintScheduled"),
        (AutomationType.EventTriggered, "TriggerHintEvent"),
        (AutomationType.Api, "TriggerHintApi")
    ];

    private readonly HashSet<AutomationStepUpsertDto> _expandedSteps = [];

    private int? _highlightedStepOrder;

    private int? _pendingScrollStepOrder;

    private EditContext? _editContext;

    private string _snapshot = string.Empty;

    private string? _loadedKey;

    private bool _isLeaving;

    private bool IsNew => !Id.HasValue;

    private bool IsDirty => !IsLoading && Snapshot(EditingEntity) != _snapshot;

    protected override async Task OnParametersSetAsync()
    {
        var key = $"{Id}|{QueryAgentId}";

        if (_loadedKey == key)
        {
            return;
        }

        _loadedKey = key;

        await LoadAsync();
    }

    private static string Snapshot(AutomationUpsertDto dto) => JsonSerializer.Serialize(dto);

    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            AvailableFunctions = [];
            AvailableEvents = [];
            DelegationTargets = [];
            _delegationTargetsLoaded = false;
            _expandedSteps.Clear();

            if (Id.HasValue)
            {
                var edit = await AutomationAppService.GetForEditAsync(Id.Value);

                EditingEntity = edit.Automation;
                IsSystem = edit.IsSystem;

                foreach (var agentId in EditingEntity.Steps
                             .Where(x => x.TargetAgentId.HasValue)
                             .Select(x => x.TargetAgentId!.Value)
                             .Distinct())
                {
                    await EnsureAgentFunctionsAsync(agentId);
                }

                if (EditingEntity.Steps.FirstOrDefault(x => x.TargetAgentId.HasValue)?.TargetAgentId is { } contextAgentId)
                {
                    await LoadAgentContextAsync(contextAgentId);
                }

                DefaultTargetAgentId = EditingEntity.Steps.FirstOrDefault(x => x.TargetAgentId.HasValue)?.TargetAgentId;
            }
            else
            {
                EditingEntity = new AutomationUpsertDto
                {
                    Type = AutomationType.Manual,
                    Priority = AutomationPriority.Normal,
                    Status = AutomationStatus.Pending,
                    StepMode = StepExecutionMode.Sequential,
                    IsActive = true,
                    MaxRetries = 3
                };
                IsSystem = false;

                var agents = await AutomationAppService.GetTargetAgentSelectListAsync(new GridPagedResultRequestDto { Top = 1 });
                HasTargetAgents = agents.Total > 0;

                var queryAgent = QueryAgentId.HasValue && HasTargetAgents
                    ? (await AutomationAppService.GetTargetAgentSelectListAsync(
                        new GridPagedResultRequestDto
                        {
                            Top = 1,
                            Filters =
                            [
                                new GridPagedResultRequestDto.GridFilterDescriptor
                                {
                                    Property = nameof(NameValueDto<Guid>.Value),
                                    FilterOperator = GridPagedResultRequestDto.GridFilterOperator.Equals,
                                    FilterValue = QueryAgentId.Value.ToString()
                                }
                            ]
                        }
                    )).Data.FirstOrDefault()
                    : null;

                DefaultTargetAgentId = (queryAgent ?? agents.Data.FirstOrDefault())?.Value;

                if (DefaultTargetAgentId is { } targetAgentId)
                {
                    await LoadAgentContextAsync(targetAgentId);
                }
                else
                {
                    Agent = new AgentUpsertDto();
                }

                AddStep();
            }

            foreach (var step in EditingEntity.Steps)
            {
                UpdateStepParameters(step, step.Action, useExistingValues: true);
            }

            if (EditingEntity.Steps.Count <= 3)
            {
                _expandedSteps.UnionWith(EditingEntity.Steps);
            }

            if (EditingEntity.Steps.Any(x => x.ExecutionType == AutomationStepExecutionType.DelegateToAgent))
            {
                await EnsureDelegationTargetsAsync();
            }

            UniversalAutomationTokens = IAgentPromptTokenProvider.GetListOfAllowedTokensForAutomation();

            _editContext = new EditContext(EditingEntity);
            _snapshot = Snapshot(EditingEntity);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            NavigationManager.NavigateTo("/automations");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadAgentContextAsync(Guid agentId)
    {
        var agent = await AgentAppService.GetAsync(agentId);

        Agent = ObjectMapper.Map<AgentDto, AgentUpsertDto>(agent);

        await LoadFunctionsAsync(agentId, agent);
        LoadAvailableEvents();
    }

    private async Task EnsureAgentFunctionsAsync(Guid agentId)
    {
        if (FunctionsByAgent.ContainsKey(agentId))
        {
            return;
        }

        try
        {
            await LoadFunctionsAsync(agentId, await AgentAppService.GetAsync(agentId));
        }
        catch (Exception ex)
        {
            FunctionsByAgent[agentId] = [];
            await HandleErrorAsync(ex);
        }
    }

    private async Task LoadFunctionsAsync(Guid agentId, AgentDto agent)
    {
        TargetAgentNames[agentId] = agent.Name;

        try
        {
            var upsert = ObjectMapper.Map<AgentDto, AgentUpsertDto>(agent);

            FunctionsByAgent[agentId] = await AgentModelAppService.AvailableFunctionsAsync(
                new AgentAvailableFunctionsRequestDto
                {
                    Id = agent.Id,
                    ModelConfig = upsert.ModelConfig,
                    McpServers = upsert.McpServers,
                    Plugins = [.. upsert.Plugins.Where(p => p.IsEnabled)]
                }
            );
        }
        catch (Exception ex)
        {
            FunctionsByAgent[agentId] = [];
            await Notify.Error(L["FailedToLoadAgentFunctions"]);
            await HandleErrorAsync(ex);
        }
    }

    private List<AgentFunctionDto> GetAvailableFunctions(AutomationStepUpsertDto step) =>
        step.TargetAgentId is { } agentId && FunctionsByAgent.TryGetValue(agentId, out var functions) ? functions : [];

    private NameValueDto<Guid>? GetTargetAgent(AutomationStepUpsertDto step) =>
        step.TargetAgentId is { } agentId
            ? new NameValueDto<Guid>(TargetAgentNames.GetValueOrDefault(agentId, agentId.ToString()), agentId)
            : null;

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadTargetAgentsAsync(
        VirtualizedAutocompleteRequest request,
        CancellationToken token)
    {
        try
        {
            var result = await AutomationAppService.GetTargetAgentSelectListAsync(
                new GridPagedResultRequestDto
                {
                    Skip = request.StartIndex,
                    Top = request.Count,
                    Filters = string.IsNullOrWhiteSpace(request.SearchText)
                        ? []
                        :
                        [
                            new GridPagedResultRequestDto.GridFilterDescriptor
                            {
                                Property = nameof(NameValueDto<Guid>.Name),
                                FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                                FilterValue = request.SearchText
                            }
                        ]
                }
            );

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(result.Data, result.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private async Task EnsureDelegationTargetsAsync()
    {
        if (_delegationTargetsLoaded)
        {
            return;
        }

        try
        {
            DelegationTargets = await AutomationAppService.GetDelegationTargetAgentsAsync();
            _delegationTargetsLoaded = true;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private static Guid? GetDelegateTargetAgentId(AutomationStepUpsertDto step)
    {
        var value = step.Parameters
            .FirstOrDefault(x => x.Name == AutomationStepParameterNames.DelegateTargetAgentId)
            ?.Value;

        return Guid.TryParse(value, out var agentId) ? agentId : null;
    }

    private static void SetDelegateTargetAgentId(AutomationStepUpsertDto step, Guid? agentId)
    {
        var parameter = step.Parameters.FirstOrDefault(x => x.Name == AutomationStepParameterNames.DelegateTargetAgentId);

        if (!agentId.HasValue)
        {
            if (parameter != null)
            {
                step.Parameters.Remove(parameter);
            }

            return;
        }

        if (parameter == null)
        {
            step.Parameters.Add(
                new AutomationStepParameterDto
                {
                    Name = AutomationStepParameterNames.DelegateTargetAgentId,
                    Value = agentId.Value.ToString()
                }
            );
        }
        else
        {
            parameter.Value = agentId.Value.ToString();
        }
    }

    private string? GetDelegateTargetName(AutomationStepUpsertDto step) =>
        GetDelegateTargetAgentId(step) is { } agentId
            ? DelegationTargets.FirstOrDefault(x => x.Value == agentId)?.Name
            : null;

    private async Task OnStepTargetChangedAsync(AutomationStepUpsertDto step, Guid? agentId)
    {
        step.TargetAgentId = agentId;

        if (agentId is not { } targetId)
        {
            return;
        }

        try
        {
            if (Agent.Id != targetId)
            {
                await LoadAgentContextAsync(targetId);
            }

            await EnsureAgentFunctionsAsync(targetId);
            UpdateStepParameters(step, step.Action, useExistingValues: true);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private void LoadAvailableEvents()
    {
        var allPluginDefinitions = AgentPluginManager.GetAllPluginDefinitions();
        AvailableEvents =
        [
            new AgentPluginEventDefinition
            {
                Name = "",
                DisplayName = LocalizableString.Create<OmniAgentResource>("Custom")
            }
        ];
        foreach (var pluginDefinition in allPluginDefinitions)
        {
            if (Agent.Plugins.All(p => p.PluginName != pluginDefinition.Name || !p.IsEnabled))
            {
                continue;
            }

            AvailableEvents.AddRange(pluginDefinition.EventDefinitions.Where(x => x.IsAutomationTrigger));
        }

        if (!string.IsNullOrEmpty(EditingEntity.TriggerEventName) && AvailableEvents.All(e => e.Name != EditingEntity.TriggerEventName))
        {
            AvailableEvents[0].Name = EditingEntity.TriggerEventName;
        }
    }

    private async Task GenerateStepsWithAIAsync()
    {
        if (string.IsNullOrWhiteSpace(EditingEntity.Description))
        {
            await Notify.Warn(L["FieldIsRequired", L["AutomationDescription"]]);
            return;
        }

        IsGeneratingSteps = true;

        try
        {
            var steps = await AutomationAppService.GenerateStepsWithAiAsync(
                new AutomationGenerateStepsDto
                {
                    Id = Agent.Id,
                    Name = Agent.Name,
                    Description = Agent.Description,
                    ModelConfig = Agent.ModelConfig,
                    McpServers = Agent.McpServers,
                    Plugins = [.. Agent.Plugins.Where(p => p.IsEnabled)],
                    AutomationDescription = EditingEntity.Description,
                    AutomationType = EditingEntity.Type,
                    StepMode = EditingEntity.StepMode,
                    TriggerEventName = EditingEntity.TriggerEventName
                }
            );

            EditingEntity.Steps = ObjectMapper.Map<List<AutomationStepDto>, List<AutomationStepUpsertDto>>(steps.Steps);

            if (DefaultTargetAgentId is { } defaultTarget)
            {
                foreach (var step in EditingEntity.Steps.Where(
                             x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                         ))
                {
                    step.TargetAgentId = defaultTarget;
                }
            }

            _expandedSteps.Clear();
            _expandedSteps.UnionWith(EditingEntity.Steps.Take(1));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsGeneratingSteps = false;
        }
    }

    private void UpdateStepParameters(AutomationStepUpsertDto step, string? selectedAction, bool useExistingValues = false)
    {
        if (step.ExecutionType == AutomationStepExecutionType.DelegateToAgent)
        {
            return;
        }

        step.Action = selectedAction;
        var existingParameters = step.Parameters;
        step.Parameters = [];

        if (string.IsNullOrWhiteSpace(selectedAction))
        {
            return;
        }

        var function = GetAvailableFunctions(step).FirstOrDefault(f => f.FullyQualifiedName == selectedAction);
        if (function == null)
        {
            return;
        }

        foreach (var param in function.Parameters)
        {
            var existingValue = useExistingValues
                ? existingParameters?.FirstOrDefault(p => p.Name == param.Name)
                : null;

            step.Parameters.Add(
                new AutomationStepParameterDto
                {
                    Name = param.Name,
                    Value = existingValue?.Value,
                    IsTemplate = existingValue?.IsTemplate ?? false
                }
            );
        }
    }

    private async Task SaveAsync()
    {
        if (_editContext == null || !await _editContext.ValidateAsync())
        {
            return;
        }

        IsSaving = true;

        try
        {
            var result = await AutomationAppService.SaveAsync(
                new AutomationSaveDto
                {
                    Automation = EditingEntity
                }
            );

            _snapshot = Snapshot(EditingEntity);

            await Notify.Success(L["EntitySaved"]);

            if (IsNew)
            {
                NavigationManager.NavigateTo($"/automations/{result.Automation.Id}");
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task DiscardAsync()
    {
        if (IsDirty && !await Message.Confirm(L["DiscardChangesConfirmation"]))
        {
            return;
        }

        await LoadAsync();
    }

    private async Task DeleteAsync()
    {
        if (IsNew || IsSystem || !await Message.Confirm(L["DeleteConfirmationMessage", EditingEntity.Name]))
        {
            return;
        }

        try
        {
            await AutomationAppService.DeleteAsync(Id!.Value);

            _isLeaving = true;
            NavigationManager.NavigateTo("/automations");
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task RunNowAsync()
    {
        if (IsNew || IsDirty)
        {
            await Notify.Warn(L["SaveBeforeRunning"]);
            return;
        }

        await AppDialogService.OpenAsync<TriggerManualAutomationModal>(
            $"{L["TriggerAutomation"]} - {EditingEntity.Name}",
            new Dictionary<string, object?>
            {
                { nameof(TriggerManualAutomationModal.AutomationId), Id!.Value },
                { nameof(TriggerManualAutomationModal.AutomationName), EditingEntity.Name }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );
    }

    private async Task OnBeforeNavigationAsync(LocationChangingContext context)
    {
        if (_isLeaving || !IsDirty)
        {
            return;
        }

        if (!await Message.Confirm(L["UnsavedChangesLeaveConfirmation"]))
        {
            context.PreventNavigation();
        }
    }

    private void SelectTrigger(AutomationType type)
    {
        EditingEntity.Type = type;

        if (type == AutomationType.Scheduled && string.IsNullOrWhiteSpace(EditingEntity.Cron) && EditingEntity.Interval == null)
        {
            EditingEntity.Cron = "0 9 * * *";
        }
    }

    private void ToggleStep(AutomationStepUpsertDto step)
    {
        if (!_expandedSteps.Remove(step))
        {
            _expandedSteps.Add(step);
        }
    }

    private static string GetTriggerTileClass(bool selected) => selected
        ? "border-emerald-600 bg-emerald-50 text-slate-900 shadow-sm ring-1 ring-emerald-600 dark:border-emerald-400 dark:bg-emerald-400/10 dark:text-white dark:ring-emerald-400"
        : "border-slate-200 bg-white text-slate-700 hover:border-emerald-400 hover:bg-emerald-50/40 dark:border-white/10 dark:bg-transparent dark:text-slate-200 dark:hover:bg-white/5";

    private string GetStepTitle(AutomationStepUpsertDto step) =>
        string.IsNullOrWhiteSpace(step.Name) ? L["UnnamedStep"] : step.Name;

    private string GetStepSummary(AutomationStepUpsertDto step)
    {
        var summary = step.ExecutionType == AutomationStepExecutionType.DelegateToAgent
            ? GetDelegateTargetName(step) ?? step.ExecutionType.GetLocalizedName(L)
            : GetSelectedStepAction(step)?.FullyQualifiedDisplayName ?? step.ExecutionType.GetLocalizedName(L);

        if (step.LoopEndOrder is { } loopEndOrder)
        {
            summary = L["LoopSummaryFormat", GetDependencyStepTitle(loopEndOrder)];
        }

        var dependencies = GetDependencies(step);
        if (dependencies.Count > 0)
        {
            var names = string.Join(", ", dependencies.Select(GetDependencyStepTitle));
            summary += $" · {L["AfterStepsFormat", names]}";
        }

        if (!string.IsNullOrWhiteSpace(step.Condition))
        {
            summary += $" · {L["ConditionSummaryFormat", step.Condition.Trim()]}";
        }

        if (!string.IsNullOrWhiteSpace(step.GoalCondition))
        {
            summary += $" · {L["GoalSummaryFormat", step.GoalCondition.Trim()]}";
        }

        return summary;
    }

    private string GetDependencyStepTitle(int order) =>
        EditingEntity.Steps.FirstOrDefault(s => s.Order == order) is { } depStep
            ? GetStepTitle(depStep)
            : order.ToString();

    private string GetDependenciesDisplayText(IEnumerable<string> values) =>
        string.Join(", ", values.Select(v => int.TryParse(v, out var order) ? GetDependencyStepTitle(order) : v));

    private bool HasStepValidationIssue(AutomationStepUpsertDto step) =>
        string.IsNullOrWhiteSpace(step.Name)
        || (AutomationStepTargetRules.RequiresTargetAgent(step.ExecutionType, step.LoopEndOrder) && step.TargetAgentId == null)
        || (step.ExecutionType == AutomationStepExecutionType.Direct && string.IsNullOrWhiteSpace(step.Action) && step.LoopEndOrder == null)
        || (step.ExecutionType is AutomationStepExecutionType.AIAssisted or AutomationStepExecutionType.Escalation or AutomationStepExecutionType.HumanInput && string.IsNullOrWhiteSpace(step.Description))
        || (step.ExecutionType == AutomationStepExecutionType.DelegateToAgent
            && (string.IsNullOrWhiteSpace(step.Description) || GetDelegateTargetAgentId(step) == null))
        || (step.ErrorPolicy == AutomationStepErrorPolicy.Compensate && step.CompensateStepOrder == null)
        || (step.LoopEndOrder.HasValue && step.MaxIterations == null)
        || (step.MaxConcurrency.HasValue && string.IsNullOrWhiteSpace(step.ForEachItems))
        || (step.ExecutionType == AutomationStepExecutionType.Wait && step.WaitSeconds == null && string.IsNullOrWhiteSpace(step.WaitUntilCondition))
        || (!string.IsNullOrWhiteSpace(step.WaitUntilCondition) && step.WaitTimeoutSeconds == null)
        || (!string.IsNullOrWhiteSpace(step.GoalCondition) && step.MaxGoalRounds == null);

    private string GetSummary()
    {
        var steps = L["StepCountFormat", EditingEntity.Steps.Count].Value;

        return EditingEntity.Type switch
        {
            AutomationType.Scheduled => L["AutomationSummaryScheduled", GetScheduleText(), steps],
            AutomationType.EventTriggered => L["AutomationSummaryEvent", GetTriggerEventText(), steps],
            AutomationType.Api => L["AutomationSummaryApi", steps],
            _ => L["AutomationSummaryManual", steps]
        };
    }

    private string GetScheduleText()
    {
        if (!string.IsNullOrWhiteSpace(EditingEntity.Cron))
        {
            try
            {
                return ExpressionDescriptor.GetDescription(
                    EditingEntity.Cron,
                    new Options
                    {
                        ThrowExceptionOnParseError = false,
                        Use24HourTimeFormat = true,
                        Locale = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
                    }
                );
            }
            catch
            {
                return EditingEntity.Cron;
            }
        }

        return EditingEntity.Interval is { Factor: { } factor, Interval: { } unit }
            ? L["EveryInterval", factor, unit.GetLocalizedName(L)]
            : L["NoScheduleYet"];
    }

    private string GetTriggerEventText() =>
        string.IsNullOrWhiteSpace(EditingEntity.TriggerEventName)
            ? L["AnEvent"]
            : GetTriggerEventDisplayName(EditingEntity.TriggerEventName);

    private Task<IEnumerable<string>> SearchTriggerEvents(string? value, System.Threading.CancellationToken token)
    {
        // First entry is the synthetic "Custom" placeholder; skip it.
        if (string.IsNullOrWhiteSpace(value))
        {
            var eventNames = AvailableEvents.Skip(1).Select(e => e.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();

            return Task.FromResult<IEnumerable<string>>(eventNames);
        }

        var matchedEventNames = AvailableEvents.Skip(1)
            .Where(
                e => e.Name.Contains(value, StringComparison.OrdinalIgnoreCase)
                     || e.DisplayName.Localize(StringLocalizerFactory).ToString().Contains(value, StringComparison.OrdinalIgnoreCase)
            )
            .Select(e => e.Name)
            .Distinct()
            .ToList();

        IEnumerable<string> result = matchedEventNames.Contains(value)
            ? matchedEventNames
            : [value, .. matchedEventNames];

        return Task.FromResult(result);
    }

    private void OnTriggerEventChanged(string? value) => EditingEntity.TriggerEventName = value;

    private string GetTriggerEventDisplayName(string eventName) =>
        AvailableEvents.FirstOrDefault(e => e.Name == eventName)?.DisplayName.Localize(StringLocalizerFactory).ToString() ?? eventName;

    private AgentFunctionDto? GetSelectedStepAction(AutomationStepUpsertDto step) =>
        GetAvailableFunctions(step).FirstOrDefault(f => f.FullyQualifiedName == step.Action);

    private Task<IEnumerable<AgentFunctionDto>> SearchStepActions(AutomationStepUpsertDto step, string? value, System.Threading.CancellationToken token)
    {
        var functions = GetAvailableFunctions(step);

        if (string.IsNullOrWhiteSpace(value))
        {
            return Task.FromResult<IEnumerable<AgentFunctionDto>>(
                functions
                    .OrderBy(f => f.PluginDisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase));
        }

        var term = value.Trim();
        var result = functions
            .Select(f => new { Function = f, Rank = GetStepActionMatchRank(f, term) })
            .Where(x => x.Rank >= 0)
            .OrderBy(x => x.Rank)
            .ThenBy(x => x.Function.PluginDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Function.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Function);

        return Task.FromResult(result);
    }

    private static int GetStepActionMatchRank(AgentFunctionDto function, string term)
    {
        if (function.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || function.FullyQualifiedDisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || function.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || function.FullyQualifiedName.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (function.PluginDisplayName?.Contains(term, StringComparison.OrdinalIgnoreCase) == true
            || function.PluginName?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)
        {
            return 1;
        }

        return function.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ? 2 : -1;
    }

    private void OnStepActionChanged(AutomationStepUpsertDto step, AgentFunctionDto? model) =>
        UpdateStepParameters(step, model?.FullyQualifiedName, useExistingValues: false);

    private EventCallback<int?> IntervalFactorCallback =>
        EventCallback.Factory.Create<int?>(this, IntervalFactorChanged);

    private EventCallback<DateTimeExpressionUnit?> IntervalUnitCallback =>
        EventCallback.Factory.Create<DateTimeExpressionUnit?>(this, IntervalUnitChanged);

    private EventCallback<DateTime?> ParamDateChanged(AutomationStepParameterDto param) =>
        EventCallback.Factory.Create<DateTime?>(this, o => param.Value = TypeConversionHelper.ChangeType<string>(o) ?? string.Empty);

    private TimeSpan? GetTimeParamValue(AutomationStepParameterDto param) =>
        TypeConversionHelper.ChangeType<TimeSpan?>(param.Value);

    private EventCallback<TimeSpan?> ParamTimeChanged(AutomationStepParameterDto param) =>
        EventCallback.Factory.Create<TimeSpan?>(this, o => param.Value = o?.ToString() ?? string.Empty);

    private EventCallback<bool> ParamIsTemplateChangedCallback(AutomationStepParameterDto param) =>
        EventCallback.Factory.Create<bool>(this, v => ParamIsTemplateChanged(param, v));

    private HashSet<int> GetDependencies(AutomationStepUpsertDto step) => [.. step.Dependencies];

    private void SetDependencies(AutomationStepUpsertDto step, IReadOnlyCollection<int>? values) =>
        step.Dependencies = values?.OrderBy(v => v).ToList() ?? [];

    private int? TimeoutSeconds
    {
        get => EditingEntity.Timeout.HasValue ? (int) EditingEntity.Timeout.Value.TotalSeconds : null;
        set => EditingEntity.Timeout = value.HasValue ? TimeSpan.FromSeconds(value.Value) : null;
    }

    private int GetMaxStepTimeoutSeconds() =>
        EditingEntity.Timeout is { TotalSeconds: >= 1 } timeout
            ? Math.Min(AgentRunLimits.MaxStepTimeoutSeconds, (int) timeout.TotalSeconds)
            : AgentRunLimits.MaxStepTimeoutSeconds;

    private EventCallback<bool> BoolParamSwitchChanged(AutomationStepParameterDto param) =>
        EventCallback.Factory.Create<bool>(this, o => param.Value = TypeConversionHelper.ChangeType<string>(o));

    private Task AddStepClick(MouseEventArgs _args)
    {
        InsertStepAt(EditingEntity.Steps.Count);
        return Task.CompletedTask;
    }

    private Task GenerateStepsClick(MouseEventArgs _args) => GenerateStepsWithAIAsync();

    private Task GenerateApiKeyClick(MouseEventArgs _args)
    {
        GenerateApiKey();
        return Task.CompletedTask;
    }

    private Task ClearApiKeyClick(MouseEventArgs _args)
    {
        ClearApiKey();
        return Task.CompletedTask;
    }

    private void OnCronChanged(string? value)
    {
        EditingEntity.Cron = value;
        if (!string.IsNullOrEmpty(value))
        {
            EditingEntity.Interval = null;
        }
    }

    private void AddStep() => InsertStepAt(EditingEntity.Steps.Count, scrollToStep: false);

    private void InsertStepBefore(AutomationStepUpsertDto step)
    {
        var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
        InsertStepAt(orderedSteps.IndexOf(step));
    }

    private void InsertStepAt(int index, bool scrollToStep = true)
    {
        var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
        var step = new AutomationStepUpsertDto
        {
            Order = orderedSteps.Count > 0 ? orderedSteps[^1].Order + 1 : 1,
            ExecutionType = AutomationStepExecutionType.Direct,
            TargetAgentId = DefaultTargetAgentId
        };

        orderedSteps.Insert(Math.Clamp(index, 0, orderedSteps.Count), step);
        EditingEntity.Steps.Add(step);
        ApplyStepOrder(orderedSteps);
        _expandedSteps.Add(step);

        if (scrollToStep)
        {
            _pendingScrollStepOrder = step.Order;
        }
    }

    private void RemoveStep(AutomationStepUpsertDto step)
    {
        EditingEntity.Steps.Remove(step);

        foreach (var remaining in EditingEntity.Steps.Where(s => s.CompensateStepOrder == step.Order))
        {
            remaining.CompensateStepOrder = null;
        }

        foreach (var remaining in EditingEntity.Steps.Where(s => s.LoopEndOrder == step.Order))
        {
            ClearLoop(remaining);
        }

        _expandedSteps.Remove(step);
        ReorderSteps();
    }

    private static void SetLoopEnd(AutomationStepUpsertDto step, int? loopEndOrder)
    {
        step.LoopEndOrder = loopEndOrder;

        if (loopEndOrder == null)
        {
            step.MaxIterations = null;
            step.UntilCondition = null;
        }
        else
        {
            step.MaxIterations ??= 1;
        }
    }

    private void ToggleLoop(AutomationStepUpsertDto step, bool isLoop)
    {
        if (!isLoop)
        {
            SetLoopEnd(step, null);
            return;
        }

        var nextOrder = EditingEntity.Steps
            .Where(s => s.Order > step.Order)
            .OrderBy(s => s.Order)
            .Select(s => (int?) s.Order)
            .FirstOrDefault();

        if (nextOrder != null)
        {
            SetLoopEnd(step, nextOrder);
        }
    }

    private static void SetForEachItems(AutomationStepUpsertDto step, string? value)
    {
        step.ForEachItems = value;

        if (string.IsNullOrWhiteSpace(value))
        {
            step.MaxConcurrency = null;
        }
    }

    private static void SetWaitUntilCondition(AutomationStepUpsertDto step, string? value)
    {
        step.WaitUntilCondition = value;

        if (string.IsNullOrWhiteSpace(value))
        {
            step.WaitTimeoutSeconds = null;
        }
    }

    private static void SetGoalCondition(AutomationStepUpsertDto step, string? value)
    {
        step.GoalCondition = value;

        if (string.IsNullOrWhiteSpace(value))
        {
            step.MaxGoalRounds = null;
        }
        else
        {
            step.MaxGoalRounds ??= 1;
        }
    }

    private static void ClearLoop(AutomationStepUpsertDto step) => SetLoopEnd(step, null);

    private void MoveStepUp(AutomationStepUpsertDto step)
    {
        var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
        var index = orderedSteps.IndexOf(step);
        if (index <= 0)
        {
            return;
        }

        (orderedSteps[index], orderedSteps[index - 1]) = (orderedSteps[index - 1], orderedSteps[index]);
        ApplyStepOrder(orderedSteps);
    }

    private void MoveStepDown(AutomationStepUpsertDto step)
    {
        var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
        var index = orderedSteps.IndexOf(step);
        if (index < 0 || index >= orderedSteps.Count - 1)
        {
            return;
        }

        (orderedSteps[index], orderedSteps[index + 1]) = (orderedSteps[index + 1], orderedSteps[index]);
        ApplyStepOrder(orderedSteps);
    }

    private void DuplicateStep(AutomationStepUpsertDto step)
    {
        var clone = new AutomationStepUpsertDto
        {
            TargetAgentId = step.TargetAgentId,
            Name = step.Name,
            Description = step.Description,
            Action = step.Action,
            Parameters = step.Parameters.Select(p => new AutomationStepParameterDto { Name = p.Name, Value = p.Value, IsTemplate = p.IsTemplate }).ToList(),
            Dependencies = [.. step.Dependencies],
            ExecutionType = step.ExecutionType,
            ForEachItems = step.ForEachItems,
            MaxConcurrency = step.MaxConcurrency,
            Condition = step.Condition,
            IsConditionAIAssisted = step.IsConditionAIAssisted,
            TimeoutSeconds = step.TimeoutSeconds,
            ErrorPolicy = step.ErrorPolicy,
            CompensateStepOrder = step.CompensateStepOrder,
            LoopEndOrder = step.LoopEndOrder,
            MaxIterations = step.MaxIterations,
            UntilCondition = step.UntilCondition,
            WaitSeconds = step.WaitSeconds,
            WaitUntilCondition = step.WaitUntilCondition,
            WaitTimeoutSeconds = step.WaitTimeoutSeconds,
            GoalCondition = step.GoalCondition,
            MaxGoalRounds = step.MaxGoalRounds,
            Order = step.Order,
        };

        EditingEntity.Steps.Add(clone);
        ReorderSteps();
        _expandedSteps.Add(clone);
    }

    private void ReorderSteps() =>
        ApplyStepOrder(EditingEntity.Steps.OrderBy(s => s.Order).ToList());

    private void ApplyStepOrder(List<AutomationStepUpsertDto> orderedSteps)
    {
        var stepByOldOrder = new Dictionary<int, AutomationStepUpsertDto>();
        foreach (var s in orderedSteps)
        {
            stepByOldOrder.TryAdd(s.Order, s);
        }

        var newOrderByStep = new Dictionary<AutomationStepUpsertDto, int>();
        for (var i = 0; i < orderedSteps.Count; i++)
        {
            newOrderByStep[orderedSteps[i]] = i + 1;
        }

        var newDependencies = new Dictionary<AutomationStepUpsertDto, List<int>>();
        var newCompensations = new Dictionary<AutomationStepUpsertDto, int?>();
        var newLoopEnds = new Dictionary<AutomationStepUpsertDto, int?>();
        foreach (var s in orderedSteps)
        {
            newDependencies[s] = [.. s.Dependencies
                .Where(d => stepByOldOrder.TryGetValue(d, out var target) && newOrderByStep[target] < newOrderByStep[s])
                .Select(d => newOrderByStep[stepByOldOrder[d]])
                .Distinct()];
            newCompensations[s] = s.CompensateStepOrder is { } compensateOrder && stepByOldOrder.TryGetValue(compensateOrder, out var compensationTarget)
                ? newOrderByStep[compensationTarget]
                : null;
            newLoopEnds[s] = s.LoopEndOrder is { } loopEndOrder && stepByOldOrder.TryGetValue(loopEndOrder, out var loopEndTarget) && newOrderByStep[loopEndTarget] > newOrderByStep[s]
                ? newOrderByStep[loopEndTarget]
                : null;
        }

        foreach (var s in orderedSteps)
        {
            s.Dependencies = newDependencies[s];
            s.CompensateStepOrder = newCompensations[s];
            s.LoopEndOrder = newLoopEnds[s];
            s.Order = newOrderByStep[s];
        }
    }

    private Dictionary<int, AutomationStepUpsertDto> GetStepByOrder()
    {
        var stepByOrder = new Dictionary<int, AutomationStepUpsertDto>();
        foreach (var step in EditingEntity.Steps)
        {
            stepByOrder.TryAdd(step.Order, step);
        }

        return stepByOrder;
    }

    private List<List<AutomationStepUpsertDto>> GetStepLayers()
    {
        var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
        if (orderedSteps.Count == 0)
        {
            return [];
        }

        if (EditingEntity.StepMode == StepExecutionMode.Sequential)
        {
            return orderedSteps.Select(s => new List<AutomationStepUpsertDto> { s }).ToList();
        }

        var stepByOrder = GetStepByOrder();
        var layerByStep = new Dictionary<AutomationStepUpsertDto, int>();
        var layers = new List<List<AutomationStepUpsertDto>>();
        var remainingSteps = orderedSteps.ToList();

        List<AutomationStepUpsertDto> GetDependenciesOf(AutomationStepUpsertDto step) =>
            step.Dependencies
                .Where(d => d != step.Order && stepByOrder.TryGetValue(d, out var dependency) && !ReferenceEquals(dependency, step))
                .Select(d => stepByOrder[d])
                .Distinct()
                .ToList();

        void PlaceStep(AutomationStepUpsertDto step, int layer)
        {
            layerByStep[step] = layer;
            while (layers.Count <= layer)
            {
                layers.Add([]);
            }

            layers[layer].Add(step);
            remainingSteps.Remove(step);
        }

        while (remainingSteps.Count > 0)
        {
            var progressed = false;
            foreach (var step in remainingSteps.ToList())
            {
                var dependencies = GetDependenciesOf(step);
                if (dependencies.All(layerByStep.ContainsKey))
                {
                    PlaceStep(step, dependencies.Count == 0 ? 0 : 1 + dependencies.Max(d => layerByStep[d]));
                    progressed = true;
                }
            }

            if (!progressed)
            {
                var step = remainingSteps[0];
                var placedDependencies = GetDependenciesOf(step).Where(layerByStep.ContainsKey).ToList();
                PlaceStep(step, placedDependencies.Count == 0 ? 0 : 1 + placedDependencies.Max(d => layerByStep[d]));
            }
        }

        return layers.Where(l => l.Count > 0).Select(l => l.OrderBy(s => s.Order).ToList()).ToList();
    }

    private List<AutomationStepUpsertDto> GetFlowPreviewSources(AutomationStepUpsertDto step)
    {
        var stepByOrder = GetStepByOrder();
        var sources = step.Dependencies
            .Where(d => d != step.Order && stepByOrder.TryGetValue(d, out var source) && !ReferenceEquals(source, step))
            .Select(d => stepByOrder[d])
            .Distinct()
            .ToList();

        if (EditingEntity.StepMode == StepExecutionMode.Sequential)
        {
            var orderedSteps = EditingEntity.Steps.OrderBy(s => s.Order).ToList();
            var index = orderedSteps.IndexOf(step);
            if (index > 0 && !sources.Contains(orderedSteps[index - 1]))
            {
                sources.Add(orderedSteps[index - 1]);
            }
        }

        return sources;
    }

    private List<(AutomationStepUpsertDto From, AutomationStepUpsertDto To)> GetFlowPreviewEdges() =>
        EditingEntity.Steps.OrderBy(s => s.Order)
            .SelectMany(step => GetFlowPreviewSources(step).Select(source => (From: source, To: step)))
            .ToList();

    private async Task OpenFlowPreviewAsync()
    {
        var result = await AppDialogService.OpenAsync<FlowPreviewModal>(
            L["FlowPreview"],
            new Dictionary<string, object?>
            {
                { nameof(FlowPreviewModal.Layers), GetStepLayers() },
                { nameof(FlowPreviewModal.Edges), GetFlowPreviewEdges() },
                { nameof(FlowPreviewModal.ExpandedStepOrders), _expandedSteps.Select(s => s.Order).ToHashSet() },
            },
            options: new DialogOptions { MaxWidth = MaxWidth.Medium, FullWidth = true });

        if (result is int order && EditingEntity.Steps.FirstOrDefault(s => s.Order == order) is { } step)
        {
            _expandedSteps.Add(step);
            _pendingScrollStepOrder = step.Order;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_pendingScrollStepOrder is not { } order)
        {
            return;
        }

        _pendingScrollStepOrder = null;
        _highlightedStepOrder = order;
        StateHasChanged();
        await ScrollStepIntoViewAsync(order);
        _ = ClearStepHighlightAsync(order);
    }

    private async Task ScrollStepIntoViewAsync(int order)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("eval", $"document.getElementById('step-{order}')?.scrollIntoView({{behavior: 'smooth', block: 'center'}})");
        }
        catch
        {
            // ignore
        }
    }

    private async Task ClearStepHighlightAsync(int order)
    {
        await Task.Delay(1800);

        if (_highlightedStepOrder == order)
        {
            _highlightedStepOrder = null;
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task StepExecutionTypeChangedAsync(AutomationStepUpsertDto step, AutomationStepExecutionType type)
    {
        if (step.ExecutionType == type)
        {
            return;
        }

        var previousType = step.ExecutionType;
        step.ExecutionType = type;

        if (previousType == AutomationStepExecutionType.Wait)
        {
            step.WaitSeconds = null;
            step.WaitUntilCondition = null;
            step.WaitTimeoutSeconds = null;
        }

        if (previousType == AutomationStepExecutionType.AIAssisted)
        {
            step.GoalCondition = null;
            step.MaxGoalRounds = null;
        }

        switch (type)
        {
            case AutomationStepExecutionType.DelegateToAgent:
                step.Action = null;
                step.Parameters = [];
                await EnsureDelegationTargetsAsync();
                break;
            case AutomationStepExecutionType.Escalation or AutomationStepExecutionType.HumanInput or AutomationStepExecutionType.Wait:
                UpdateStepParameters(step, null);
                break;
            default:
                UpdateStepParameters(step, step.Action);
                break;
        }

        if (AutomationStepTargetRules.RequiresTargetAgent(step.ExecutionType, step.LoopEndOrder) && step.TargetAgentId == null)
        {
            step.TargetAgentId = DefaultTargetAgentId;
        }
    }

    private void ParamIsTemplateChanged(AutomationStepParameterDto param, bool isTemplate)
    {
        if (param.IsTemplate != isTemplate && !isTemplate)
        {
            param.Value = null;
        }

        param.IsTemplate = isTemplate;
    }

    private void IntervalFactorChanged(int? factor)
    {
        EditingEntity.Interval = factor.HasValue ? new DateTimeExpression(factor.Value, EditingEntity.Interval?.Interval ?? DateTimeExpressionUnit.Hour) : null;
        EditingEntity.Cron = EditingEntity.Interval != null ? null : EditingEntity.Cron;
    }

    private void IntervalUnitChanged(DateTimeExpressionUnit? unit)
    {
        EditingEntity.Interval = unit.HasValue ? new DateTimeExpression(EditingEntity.Interval?.Factor ?? 0, unit.Value) : null;
        EditingEntity.Cron = EditingEntity.Interval != null ? null : EditingEntity.Cron;
    }

    private void MultipleValuesChanged(List<string>? values, AutomationStepParameterDto param) =>
        param.Value = JsonSerializer.Serialize(values ?? []);

    private List<string> DeserializeList(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(value) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private Dictionary<string, string> DeserializeDict(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(value) ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    private void SerializeDict(Dictionary<string, string> dict, AutomationStepParameterDto param)
    {
        param.Value = JsonSerializer.Serialize(dict);
        InvokeAsync(StateHasChanged);
    }

    private void UpdateDictKey(Dictionary<string, string> dict, string oldKey, string? newKey, AutomationStepParameterDto param)
    {
        newKey ??= string.Empty;

        if (oldKey != newKey && dict.ContainsKey(oldKey))
        {
            var value = dict[oldKey];
            dict.Remove(oldKey);
            dict[newKey] = value;
            SerializeDict(dict, param);
        }
    }

    private void UpdateDictValue(Dictionary<string, string> dict, string key, string? value, AutomationStepParameterDto param)
    {
        dict[key] = value ?? string.Empty;
        SerializeDict(dict, param);
    }

    private void RemoveDictEntry(Dictionary<string, string> dict, string key, AutomationStepParameterDto param)
    {
        dict.Remove(key);
        SerializeDict(dict, param);
    }

    private void AddDictEntry(Dictionary<string, string> dict, AutomationStepParameterDto param)
    {
        var newKey = $"key{dict.Count + 1}";
        while (dict.ContainsKey(newKey))
        {
            newKey = $"key{int.Parse(newKey.Substring(3)) + 1}";
        }

        dict[newKey] = "";
        SerializeDict(dict, param);
    }

    private void GenerateApiKey()
    {
        using var rng = RandomNumberGenerator.Create();
        var key = new byte[40];
        rng.GetBytes(key);
        EditingEntity.ApiKey = Base64Url.Encode(key);
    }

    private void ClearApiKey()
    {
        EditingEntity.ApiKey = null;
    }

    private string GetApiUrl()
    {
        if (EditingEntity.Id.HasValue)
        {
            return $"{GetInternalApiUrl()}/api/integration/agent/execute/{EditingEntity.Id.Value}";
        }

        return string.Empty;
    }

    private string GetWebhookUrl()
    {
        if (EditingEntity.Id.HasValue)
        {
            return $"{GetInternalApiUrl()}/api/integration/webhook/{EditingEntity.Id.Value}";
        }

        return string.Empty;
    }

    private string GetInternalApiUrl() =>
        (Configuration["App:InternalApiUrl"] ?? NavigationManager.BaseUri).RemovePostFix("/");

    private async Task HandleFileUpload(InputFileChangeEventArgs e, AutomationStepParameterDto param)
    {
        var file = e.File;
        if (file.Size > MaxFileLength)
        {
            throw new Exception(L["FileLengthExceeded", MaxFileLength.Bytes().Humanize()]);
        }

        using var stream = file.OpenReadStream(MaxFileLength);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        var bytes = ms.ToArray();
        param.Value = Convert.ToBase64String(bytes);
    }
}