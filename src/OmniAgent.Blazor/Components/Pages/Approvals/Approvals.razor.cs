using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Services;

namespace OmniAgent.Blazor.Components.Pages.Approvals;

public partial class Approvals : IDisposable
{
    [Inject]
    private IApprovalAppService ApprovalAppService { get; set; } = null!;

    [Inject]
    private GridRequestFactory GridRequestFactory { get; set; } = null!;

    private MudDataGrid<ApprovalRequestDto> Grid { get; set; } = null!;

    private List<FileApprovalRequestDto> FileRequests { get; set; } = [];

    private bool Refreshing { get; set; }

    private readonly HashSet<Guid> _decidingIds = [];

    private readonly Dictionary<Guid, string?> _answers = [];

    private readonly HashSet<string> _decidingFileIds = [];

    private readonly CancellationTokenSource _pollingCancellation = new();

    protected override async Task OnInitializedAsync()
    {
        await LoadFilesAsync();

        _ = PollPendingAsync(_pollingCancellation.Token);
    }

    public void Dispose()
    {
        _pollingCancellation.Cancel();
        _pollingCancellation.Dispose();
    }

    private async Task RefreshClick(MouseEventArgs _args)
    {
        Refreshing = true;

        await ReloadAsync();

        Refreshing = false;
    }

    private bool IsDeciding(ApprovalRequestDto request) => _decidingIds.Contains(request.Id);

    private bool IsDeciding(FileApprovalRequestDto request) => _decidingFileIds.Contains(request.Id);

    private string? GetAnswer(Guid id) => _answers.GetValueOrDefault(id);

    private void SetAnswer(Guid id, string? answer) => _answers[id] = answer;

    private async Task ReloadAsync()
    {
        await LoadFilesAsync();
        StateHasChanged();
        await Grid.ReloadServerData();
    }

    private async Task LoadFilesAsync()
    {
        try
        {
            FileRequests = await ApprovalAppService.GetPendingFileListAsync();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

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
                    Approved = approved,
                    Answer = approved ? GetAnswer(request.Id) : null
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

        await Grid.ReloadServerData();
    }

    private async Task DecideFileClick(FileApprovalRequestDto request, bool approved)
    {
        if (!approved && !await Message.Confirm(L["ApprovalRejectConfirmation", request.Action]))
        {
            return;
        }

        _decidingFileIds.Add(request.Id);

        try
        {
            await ApprovalAppService.DecideFileAsync(
                new FileApprovalDecideDto
                {
                    Id = request.Id,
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
            _decidingFileIds.Remove(request.Id);
        }

        await LoadFilesAsync();
    }

    private async Task<GridData<ApprovalRequestDto>> ServerReload(GridState<ApprovalRequestDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var input = GridRequestFactory.Create(Grid, state);

        try
        {
            var result = await ApprovalAppService.GetPendingGridPagedListAsync(input);

            return new GridData<ApprovalRequestDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<ApprovalRequestDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task PollPendingAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

                await InvokeAsync(ReloadAsync);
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
}