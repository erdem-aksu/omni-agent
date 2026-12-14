using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CronExpressionDescriptor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Extensions;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AutomationList
{
    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    private List<ManagedAutomationSummaryDto> Items { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    private bool CanViewAllUsers { get; set; }

    private bool HasAgents { get; set; } = true;

    private string? _search;

    private bool? _statusFilter;

    private Guid? _agentFilter;

    private bool _showSystem;

    private bool _allUsers;

    private static readonly (bool? Value, string LabelKey)[] StatusOptions =
    [
        (null, "All"),
        (true, "Active"),
        (false, "Paused")
    ];

    private List<ManagedAutomationSummaryDto> Filtered => Items
        .Where(x => _statusFilter == null || x.IsActive == _statusFilter)
        .Where(x => _agentFilter == null || x.AgentId == _agentFilter)
        .Where(
            x => string.IsNullOrWhiteSpace(_search)
                 || ContainsText(x.Name, _search)
                 || ContainsText(x.Description, _search)
                 || ContainsText(x.AgentName, _search)
        )
        .ToList();

    private List<(Guid Id, string Name)> AgentOptions => Items
        .GroupBy(x => x.AgentId)
        .Select(x => (x.Key, x.First().AgentName ?? string.Empty))
        .OrderBy(x => x.Item2, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    protected override async Task OnInitializedAsync()
    {
        CanViewAllUsers = await IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        try
        {
            var agents = await AgentAppService.GetGridPagedListAsync(new AgentGridPagedResultRequestDto { Top = 1 });
            HasAgents = agents.Total > 0;
        }
        catch
        {
            // ignore
        }

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            Items = await AutomationAppService.GetListAsync(
                new AutomationListRequestDto
                {
                    IncludeAllUsers = _allUsers,
                    IncludeSystem = _showSystem,
                    IncludeShared = true
                }
            );
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void NewAutomationClick(MouseEventArgs _args) =>
        NavigationManager.NavigateTo(_agentFilter.HasValue ? $"/automations/new?agentId={_agentFilter}" : "/automations/new");

    private void OnSearchChanged(string value) => _search = value;

    private void OnAgentFilterChanged(Guid? value) => _agentFilter = value;

    private void SetStatusFilter(bool? value) => _statusFilter = value;

    private void ClearFilters()
    {
        _search = null;
        _statusFilter = null;
        _agentFilter = null;
    }

    private async Task OnShowSystemChanged(bool value)
    {
        _showSystem = value;
        await LoadAsync();
    }

    private async Task OnAllUsersChanged(bool value)
    {
        _allUsers = value;
        await LoadAsync();
    }

    private int CountFor(bool? status) => status == null ? Items.Count : Items.Count(x => x.IsActive == status);

    private async Task ToggleActiveAsync(ManagedAutomationSummaryDto item, bool isActive)
    {
        try
        {
            var edit = await AutomationAppService.GetForEditAsync(item.Id);

            edit.Automation.IsActive = isActive;

            await AutomationAppService.SaveAsync(
                new AutomationSaveDto
                {
                    AgentId = edit.AgentId,
                    Automation = edit.Automation
                }
            );

            item.IsActive = isActive;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task TriggerManualAutomationAsync(ManagedAutomationSummaryDto item)
    {
        var result = await AppDialogService.OpenAsync<TriggerManualAutomationModal>(
            $"{L["TriggerAutomation"]} - {item.Name}",
            new Dictionary<string, object?>
            {
                { nameof(TriggerManualAutomationModal.AutomationId), item.Id },
                { nameof(TriggerManualAutomationModal.AutomationName), item.Name }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result is true)
        {
            await LoadAsync();
        }
    }

    private static bool ContainsText(string? value, string search) =>
        !string.IsNullOrEmpty(value) && value.Contains(search, StringComparison.CurrentCultureIgnoreCase);

    private static string GetRunStateKey(ManagedAutomationSummaryDto item) => item.Status switch
    {
        AutomationStatus.InProgress => "RunStateRunning",
        AutomationStatus.Failed => "RunStateFailed",
        _ => item.LastExecution.HasValue ? "RunStateOk" : "RunStateNever"
    };

    private static string GetRunStateDotClass(ManagedAutomationSummaryDto item) => item.Status switch
    {
        AutomationStatus.InProgress => "bg-amber-500 animate-pulse",
        AutomationStatus.Failed => "bg-red-500",
        _ => item.LastExecution.HasValue ? "bg-emerald-500" : "bg-slate-300 dark:bg-white/20"
    };

    private string GetTriggerText(ManagedAutomationSummaryDto item) => item.Type switch
    {
        AutomationType.Scheduled when !string.IsNullOrWhiteSpace(item.Cron) => DescribeCron(item.Cron),
        AutomationType.EventTriggered when !string.IsNullOrWhiteSpace(item.TriggerEventName) => item.TriggerEventName,
        _ => item.Type.GetLocalizedName(L)
    };

    private static string DescribeCron(string cron)
    {
        try
        {
            return ExpressionDescriptor.GetDescription(
                cron,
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
            return cron;
        }
    }

    private static string FormatTime(DateTime? value) =>
        value.HasValue ? value.Value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : "-";
}