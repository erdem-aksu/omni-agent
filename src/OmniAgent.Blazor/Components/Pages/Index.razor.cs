using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Hangfire;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Reports;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Index
{
    [Inject]
    private IReportAppService ReportAppService { get; set; } = null!;

    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    [Inject]
    private IApprovalAppService ApprovalAppService { get; set; } = null!;

    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Inject]
    private JobStorage JobStorage { get; set; } = null!;

    private bool CanViewBackgroundJobs { get; set; }

    private bool CanViewApprovals { get; set; }

    private BackgroundJobStatisticsModel BackgroundJobStatistics { get; } = new();

    private AgentStatisticsDto AgentStatistics { get; set; } = new();

    private TokenUsageDto TokenUsage { get; set; } = new();

    private List<AgentListDto> RecentAgents { get; set; } = [];

    private List<ApprovalRequestDto> PendingApprovals { get; set; } = [];

    private int PendingApprovalCount { get; set; }

    private IReadOnlyList<ManagedAutomationSummaryDto> RecentRuns { get; set; } = [];

    protected override Task OnInitializedAsync() => LoadStatisticsAsync();

    private Task RefreshClick(MouseEventArgs _args) => LoadStatisticsAsync();

    private async Task LoadStatisticsAsync()
    {
        using var loading = AppStateManager.SetLoading();

        CanViewBackgroundJobs = await IsGrantedAsync(OmniAgentPermissions.BackgroundJobs);

        if (CanViewBackgroundJobs)
        {
            LoadBackgroundJobStatistics();
        }

        TokenUsage = await ReportAppService.GetMyTokenUsageAsync();

        var agentStatsTask = ReportAppService.GetAgentStatisticsAsync();
        var agentsTask = AgentAppService.GetGridPagedListAsync(
            new AgentGridPagedResultRequestDto
            {
                Top = 3,
                Sorts =
                [
                    new GridPagedResultRequestDto.GridSortDescriptor
                    {
                        Property = nameof(AgentListDto.CreationTime),
                        SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending
                    }
                ]
            }
        );

        await Task.WhenAll(agentStatsTask, agentsTask);

        AgentStatistics = agentStatsTask.Result;
        RecentAgents = agentsTask.Result.Data;

        await LoadPendingApprovalsAsync();
        await LoadRecentRunsAsync();
    }

    private async Task LoadPendingApprovalsAsync()
    {
        CanViewApprovals = await IsGrantedAsync(OmniAgentPermissions.Agents.Default);

        if (!CanViewApprovals)
        {
            return;
        }

        var approvals = await ApprovalAppService.GetPendingGridPagedListAsync(
            new GridPagedResultRequestDto
            {
                Top = 3,
                Sorts =
                [
                    new GridPagedResultRequestDto.GridSortDescriptor
                    {
                        Property = nameof(ApprovalRequestDto.RequestedAtUtc),
                        SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending
                    }
                ]
            }
        );

        PendingApprovalCount = approvals.Total;
        PendingApprovals = approvals.Data;
    }

    private async Task LoadRecentRunsAsync()
    {
        var automations = await AutomationAppService.GetPagedListAsync(
            new AutomationListRequestDto
            {
                HasExecution = true,
                PageSize = 3,
                OrderBy = $"{nameof(ManagedAutomationSummaryDto.LastExecution)} desc"
            }
        );

        RecentRuns = automations.Items;
    }

    private static string GetRunStateKey(AutomationStatus status) => status switch
    {
        AutomationStatus.InProgress => "RunStateRunning",
        AutomationStatus.Failed => "RunStateFailed",
        _ => "RunStateOk"
    };

    private static string GetRunBadgeClass(AutomationStatus status) => status switch
    {
        AutomationStatus.InProgress => "oa-badge-warning",
        AutomationStatus.Failed => "oa-badge-danger",
        _ => "oa-badge-success"
    };

    private static string FormatTime(DateTime value) => value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    private void LoadBackgroundJobStatistics()
    {
        var monitoringApi = JobStorage.GetMonitoringApi();
        var baseStatistics = monitoringApi.GetStatistics();

        var beginDate = DateTimeHelper.Now.Date;
        BackgroundJobStatistics.TodaySucceeded = monitoringApi.HourlySucceededJobs().Where(p => DateTimeHelper.ConvertToCurrentTime(p.Key, DateTimeKind.Utc) >= beginDate).Sum(p => p.Value);
        BackgroundJobStatistics.TodayFailed = monitoringApi.HourlyFailedJobs().Where(p => DateTimeHelper.ConvertToCurrentTime(p.Key, DateTimeKind.Utc) >= beginDate).Sum(p => p.Value);
        BackgroundJobStatistics.Enqueued = baseStatistics.Enqueued;
        BackgroundJobStatistics.Recurring = baseStatistics.Recurring;
    }

    private class BackgroundJobStatisticsModel
    {
        public long Enqueued { get; set; }

        public long Recurring { get; set; }

        public long TodaySucceeded { get; set; }

        public long TodayFailed { get; set; }
    }
}