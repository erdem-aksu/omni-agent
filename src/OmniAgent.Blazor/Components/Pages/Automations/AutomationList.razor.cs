using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CronExpressionDescriptor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AutomationList
{
    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    private AutomationPagedListDto Items { get; set; } = new();

    private AutomationListRequestDto Filter { get; } = new() { PageSize = 12 };

    private NameValueDto<Guid>? _selectedAgent;

    private bool IsLoading { get; set; } = true;

    private bool CanViewAllUsers { get; set; }

    private bool HasAgents { get; set; } = true;

    private static readonly (bool? Value, string LabelKey)[] StatusOptions =
    [
        (null, "All"),
        (true, "Active"),
        (false, "Paused")
    ];

    private bool HasActiveFilters => !string.IsNullOrWhiteSpace(Filter.Search) || Filter.IsActive != null || Filter.AgentId != null;

    protected override async Task OnInitializedAsync()
    {
        CanViewAllUsers = await IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        try
        {
            var agents = await AutomationAppService.GetTargetAgentSelectListAsync(new GridPagedResultRequestDto { Top = 1 });
            HasAgents = agents.Total > 0;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        await LoadAsync(0);
    }

    private async Task LoadAsync(int pageIndex)
    {
        IsLoading = true;

        try
        {
            Filter.PageIndex = pageIndex;

            Items = await AutomationAppService.GetPagedListAsync(Filter);

            if (Items.Items.Count == 0 && Items.TotalCount > 0 && pageIndex > 0)
            {
                await LoadAsync(Items.TotalPages - 1);
            }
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
        NavigationManager.NavigateTo(Filter.AgentId.HasValue ? $"/automations/new?agentId={Filter.AgentId}" : "/automations/new");

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;
        return LoadAsync(0);
    }

    private Task OnAgentFilterChanged(NameValueDto<Guid>? value)
    {
        _selectedAgent = value;
        Filter.AgentId = value?.Value;
        return LoadAsync(0);
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadAgentsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        try
        {
            var result = await AutomationAppService.GetAgentSelectListAsync(
                new AutomationAgentSelectRequestDto
                {
                    IncludeAllUsers = Filter.IncludeAllUsers,
                    IncludeSystem = Filter.IncludeSystem,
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

    private Task SetStatusFilter(bool? value)
    {
        Filter.IsActive = value;
        return LoadAsync(0);
    }

    private Task ClearFilters()
    {
        Filter.Search = null;
        Filter.IsActive = null;
        Filter.AgentId = null;
        _selectedAgent = null;
        return LoadAsync(0);
    }

    private Task OnPageChanged(int page) => LoadAsync(page);

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;
        return LoadAsync(0);
    }

    private Task OnShowSystemChanged(bool value)
    {
        Filter.IncludeSystem = value;
        Filter.AgentId = null;
        _selectedAgent = null;
        return LoadAsync(0);
    }

    private Task OnAllUsersChanged(bool value)
    {
        Filter.IncludeAllUsers = value;
        Filter.AgentId = null;
        _selectedAgent = null;
        return LoadAsync(0);
    }

    private int CountFor(bool? status) => status switch
    {
        null => Items.ActiveCount + Items.PausedCount,
        true => Items.ActiveCount,
        false => Items.PausedCount
    };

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

            await LoadAsync(Filter.PageIndex);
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
            await LoadAsync(Filter.PageIndex);
        }
    }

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