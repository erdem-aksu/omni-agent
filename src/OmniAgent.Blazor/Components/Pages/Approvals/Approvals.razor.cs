using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Approvals;

public partial class Approvals : IDisposable
{
    [Inject]
    private IApprovalAppService ApprovalAppService { get; set; } = null!;

    private MudDataGrid<ApprovalRequestDto> Grid { get; set; } = null!;

    private List<ApprovalRequestDto> PendingApprovals { get; set; } = [];

    private bool Refreshing { get; set; }

    private string _pendingSignature = string.Empty;

    private readonly HashSet<string> _decidingIds = [];

    private readonly CancellationTokenSource _pollingCancellation = new();

    protected override async Task OnInitializedAsync()
    {
        await LoadPendingAsync();

        _ = PollPendingAsync(_pollingCancellation.Token);
    }

    public void Dispose()
    {
        _pollingCancellation.Cancel();
        _pollingCancellation.Dispose();
    }

    private Task RefreshClick(MouseEventArgs _args) => LoadPendingAsync();

    private bool IsDeciding(ApprovalRequestDto request) => _decidingIds.Contains(request.Id);

    private static string GetFolderDisplay(ApprovalRequestDto request) =>
        !string.IsNullOrWhiteSpace(request.DirectoryPath) ? request.DirectoryPath : request.NodeName ?? string.Empty;

    private string GetSourceBadgeClass(ApprovalRequestDto request) =>
        request.Source == "database" ? "oa-badge-info" : "oa-badge-light";

    private async Task DecideClick(ApprovalRequestDto request, bool approved)
    {
        if (!approved && !await Message.Confirm(L["ApprovalRejectConfirmation", request.Action]))
        {
            return;
        }

        _decidingIds.Add(request.Id);

        try
        {
            await ApprovalAppService.DecideAsync(
                new ApprovalDecideDto
                {
                    Id = request.Id,
                    RequestId = request.RequestId,
                    DirectoryPath = request.DirectoryPath,
                    Approved = approved
                }
            );

            await Message.Success(approved ? L["ApprovalApproved"] : L["ApprovalRejected"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
        finally
        {
            _decidingIds.Remove(request.Id);
        }

        await LoadPendingAsync();
    }

    private async Task LoadPendingAsync()
    {
        Refreshing = true;

        try
        {
            var pendingApprovals = await ApprovalAppService.GetPendingAsync();

            PendingApprovals = pendingApprovals;
            _pendingSignature = GetSignature(pendingApprovals);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        Refreshing = false;
    }

    private async Task PollPendingAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

                var pendingApprovals = await ApprovalAppService.GetPendingAsync();
                var signature = GetSignature(pendingApprovals);

                if (signature == _pendingSignature)
                {
                    continue;
                }

                PendingApprovals = pendingApprovals;
                _pendingSignature = signature;

                await InvokeAsync(StateHasChanged);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                // ignore
            }
        }
    }

    private static string GetSignature(IEnumerable<ApprovalRequestDto> pendingApprovals) =>
        string.Join(";", pendingApprovals.Select(x => $"{x.DirectoryPath}|{x.Id}"));
}