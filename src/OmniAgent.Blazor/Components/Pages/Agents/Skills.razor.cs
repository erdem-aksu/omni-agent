using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class Skills
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    private static readonly int[] PageSizeOptions = [12, 24, 48, 96];

    private PagedListRequestDto Filter { get; } = new() { PageSize = PageSizeOptions[0], OrderBy = $"{nameof(AgentSkillDto.Name)} asc" };

    private string SortBy => Filter.OrderBy!.Split(' ')[0];

    private bool SortDescending => Filter.OrderBy!.EndsWith(" desc");

    private PagedListDto<AgentSkillDto>? Items { get; set; }

    private List<AgentSkillProposalDto> Proposals { get; set; } = [];

    protected override Task OnInitializedAsync() => ReloadAsync();

    private async Task LoadAsync(int pageIndex)
    {
        try
        {
            Filter.PageIndex = pageIndex;

            Items = await AgentSkillAppService.GetPagedListAsync(Filter);

            if (Items.Items.Count == 0 && Items.TotalCount > 0 && pageIndex > 0)
            {
                await LoadAsync(Items.TotalPages - 1);
            }
        }
        catch (Exception e)
        {
            Items ??= new();
            await HandleErrorAsync(e);
        }
    }

    private async Task ReloadAsync()
    {
        await LoadAsync(Filter.PageIndex);

        try
        {
            Proposals = await AgentSkillAppService.GetProposalsAsync();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentSkillDto.Name), L["Name"] },
        { nameof(AgentSkillDto.LastModificationTime), L["LastModificationTime"] }
    };

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;
        return LoadAsync(0);
    }

    private Task OnSortChanged((string? Value, bool Descending) sort)
    {
        Filter.OrderBy = $"{sort.Value ?? nameof(AgentSkillDto.Name)} {(sort.Descending ? "desc" : "asc")}";
        return LoadAsync(0);
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;
        return LoadAsync(0);
    }

    private Task ClearFilters() => OnSearchChanged("");

    private Task AddClick(MouseEventArgs _args) => OpenUpsertModalAsync();

    private async Task ImportClick(MouseEventArgs _args)
    {
        var result = await AppDialogService.OpenAsync<AgentSkillImportModal>(
            L["ImportSkill"],
            new Dictionary<string, object?>(),
            options: new DialogOptions { MaxWidth = MaxWidth.Medium, FullWidth = true }
        );

        if (result != null)
        {
            await ReloadAsync();
        }
    }

    private async Task ReviewAsync(AgentSkillProposalDto proposal)
    {
        var result = await AppDialogService.OpenAsync<AgentSkillProposalModal>(
            $"{L["SkillProposals"]} - {proposal.Proposed.Name}",
            new Dictionary<string, object?> { { nameof(AgentSkillProposalModal.Proposal), proposal } },
            options: LargeDialog()
        );

        if (result != null)
        {
            await ReloadAsync();
        }
    }

    private async Task OpenUpsertModalAsync(AgentSkillDto? entity = null)
    {
        var result = await AppDialogService.OpenAsync<AgentSkillUpsertModal>(
            entity == null ? L["AddSkill"] : $"{L["EditSkill"]} - {entity.Name}",
            new Dictionary<string, object?> { { nameof(AgentSkillUpsertModal.Id), entity?.Id } },
            options: LargeDialog()
        );

        if (result != null)
        {
            await ReloadAsync();
        }
    }

    private static DialogOptions LargeDialog() => new()
    {
        MaxWidth = MaxWidth.Large,
        FullWidth = true
    };

    private async Task DeleteAsync(AgentSkillDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await AgentSkillAppService.DeleteAsync(entity.Id);
                await ReloadAsync();
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }
}