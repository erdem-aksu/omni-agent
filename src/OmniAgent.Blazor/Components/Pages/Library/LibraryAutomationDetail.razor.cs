using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Library;

public partial class LibraryAutomationDetail
{
    [Parameter]
    public Guid Id { get; set; }

    [Inject]
    private ILibraryAutomationPublicAppService LibraryAutomationService { get; set; } = null!;

    private LibraryAutomationPublicDto? LibraryAutomation { get; set; }
    private bool IsLoading { get; set; } = true;
    private bool IsCloning { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        await LoadLibraryAutomationAsync();
    }

    private async Task LoadLibraryAutomationAsync()
    {
        IsLoading = true;
        StateHasChanged();

        try
        {
            LibraryAutomation = await LibraryAutomationService.GetPublicAsync(Id);
        }
        catch
        {
            LibraryAutomation = null;
        }
        finally
        {
            IsLoading = false;
            StateHasChanged();
        }
    }

    private async Task CloneLibraryAutomationAsync()
    {
        if (LibraryAutomation == null)
        {
            return;
        }

        IsCloning = true;
        try
        {
            var cloneResult = await AppDialogService.OpenAsync<CreateAutomationFromLibraryModal>(
                L["CreateAgent"],
                new Dictionary<string, object?>
                {
                    { nameof(CreateAutomationFromLibraryModal.LibraryAutomationId), LibraryAutomation.Id },
                    { nameof(CreateAutomationFromLibraryModal.LibraryAutomationName), LibraryAutomation.Name }
                },
                options: new DialogOptions
                {
                    MaxWidth = MaxWidth.Small,
                    FullWidth = true
                }
            );

            if (cloneResult is LibraryAutomationCloneResultDto cloneResultDto)
            {
                await Notify.Success(L["AgentCreated"]);
                NavigationManager.NavigateTo($"/agents/{cloneResultDto.AgentId}");
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsCloning = false;
        }
    }

    private static string GetCategoryTileClass(string? color) => color switch
    {
        "sky" => "bg-sky-50 dark:bg-sky-400/10",
        "amber" => "bg-amber-50 dark:bg-amber-400/10",
        "violet" => "bg-violet-50 dark:bg-violet-400/10",
        "rose" => "bg-rose-50 dark:bg-rose-400/10",
        "cyan" => "bg-cyan-50 dark:bg-cyan-400/10",
        "teal" => "bg-teal-50 dark:bg-teal-400/10",
        _ => "bg-emerald-50 dark:bg-emerald-400/10"
    };

    private static string GetCategoryIconClass(string? color) => color switch
    {
        "sky" => "text-sky-500",
        "amber" => "text-amber-600 dark:text-amber-400",
        "violet" => "text-violet-500",
        "rose" => "text-rose-500",
        "cyan" => "text-cyan-600 dark:text-cyan-400",
        "teal" => "text-teal-600 dark:text-teal-400",
        _ => "text-emerald-600 dark:text-emerald-400"
    };

    private static string GetCategoryIcon(string? icon) =>
        string.IsNullOrWhiteSpace(icon) ? "smart_toy" : icon;

    private void NavigateToLibrary()
    {
        NavigationManager.NavigateTo("/library");
    }
}