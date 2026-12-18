using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;

namespace OmniAgent.Blazor.Components.Pages;

public partial class BackgroundJobs
{
    [Inject]
    private JobStorage JobStorage { get; set; } = null!;

    private MudDataGrid<RecurringJobDto> RecurringGrid { get; set; } = null!;

    private MudDataGrid<FailedJobModel> FailedGrid { get; set; } = null!;

    private List<RecurringJobDto> RecurringJobs { get; set; } = [];

    protected override Task OnInitializedAsync()
    {
        var connection = JobStorage.GetConnection();

        RecurringJobs = connection.GetRecurringJobs();

        foreach (var job in RecurringJobs)
        {
            job.LastExecution = ToUserTime(job.LastExecution);
            job.NextExecution = ToUserTime(job.NextExecution);
        }

        return Task.CompletedTask;
    }

    private Task<GridData<FailedJobModel>> FailedJobsServerReload(GridState<FailedJobModel> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var monitoringApi = JobStorage.GetMonitoringApi();

        var jobs = monitoringApi.FailedJobs(state.Page * state.PageSize, state.PageSize)
            .Select(
                p => new FailedJobModel
                {
                    JobId = p.Key,
                    JobName = p.Value.Job != null
                        ? p.Value.Job.Type.IsGenericType
                            ? p.Value.Job.Type.GenericTypeArguments[0].Name
                            : p.Value.Job.Type.Name
                        : null,
                    Reason = p.Value.Reason,
                    FailedAt = ToUserTime(p.Value.FailedAt),
                    ExceptionType = p.Value.ExceptionType,
                    ExceptionMessage = p.Value.ExceptionMessage,
                    ExceptionDetails = p.Value.ExceptionDetails
                }
            )
            .ToList();

        return Task.FromResult(new GridData<FailedJobModel> { Items = jobs, TotalItems = (int) monitoringApi.FailedCount() });
    }

    private DateTime? ToUserTime(DateTime? value) =>
        value.HasValue ? DateTimeHelper.ConvertToTimeZone(value.Value, AppStateManager.TimeZone) : null;

    private async Task OpenJobDashboard(MouseEventArgs _args)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("open", "/hangfire", "_blank");
        }
        catch
        {
            // ignore
        }
    }

    private async Task OpenJobDetails(string jobId)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("open", $"/hangfire/jobs/details/{jobId}", "_blank");
        }
        catch
        {
            // ignore
        }
    }

    public class FailedJobModel
    {
        public string? JobId { get; set; }

        public string? JobName { get; set; }

        public string? Reason { get; set; }

        public DateTime? FailedAt { get; set; }

        public string? ExceptionType { get; set; }

        public string? ExceptionMessage { get; set; }

        public string? ExceptionDetails { get; set; }
    }
}