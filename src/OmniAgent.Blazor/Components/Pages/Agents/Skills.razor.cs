using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class Skills
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    private static readonly int[] PageSizeOptions = [12, 24, 48, 96];

    private string _searchText = "";

    private string _sortBy = nameof(AgentSkillDto.Name);

    private bool _sortDescending;

    private int _page;

    private int _pageSize = PageSizeOptions[0];

    private List<AgentSkillDto>? Items { get; set; }

    private List<AgentSkillProposalDto> Proposals { get; set; } = [];

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            Items = await AgentSkillAppService.GetListAsync();
            Proposals = await AgentSkillAppService.GetProposalsAsync();
        }
        catch (Exception e)
        {
            Items ??= [];
            await HandleErrorAsync(e);
        }
    }

    private List<AgentSkillDto> GetFilteredSkills()
    {
        var search = _searchText.Trim();
        var skills = Items!.Where(
            x => x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                 || x.Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true
        );

        Func<AgentSkillDto, object?> keySelector = _sortBy == nameof(AgentSkillDto.LastModificationTime)
            ? x => x.LastModificationTime ?? x.CreationTime
            : x => x.Name;

        return (_sortDescending ? skills.OrderByDescending(keySelector) : skills.OrderBy(keySelector)).ToList();
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentSkillDto.Name), L["Name"] },
        { nameof(AgentSkillDto.LastModificationTime), L["LastModificationTime"] }
    };

    private void OnSearchChanged(string value)
    {
        _searchText = value;
        _page = 0;
    }

    private void OnSortChanged((string? Value, bool Descending) sort)
    {
        _sortBy = sort.Value ?? nameof(AgentSkillDto.Name);
        _sortDescending = sort.Descending;
        _page = 0;
    }

    private void OnPageChanged(int page) => _page = page;

    private void OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        _page = 0;
    }

    private void ClearFilters() => OnSearchChanged("");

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
            await LoadAsync();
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
            await LoadAsync();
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
            await LoadAsync();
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
                await LoadAsync();
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }
}