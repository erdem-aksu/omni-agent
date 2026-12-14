using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentSkillsTab
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    private List<AgentSkillDto>? Skills { get; set; }

    private string _searchText = "";

    private ListFilter _filter = ListFilter.All;

    private int _page;

    private int _pageSize = 12;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Skills = await AgentSkillAppService.GetListAsync();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private List<AgentSkillDto> GetFilteredSkills(HashSet<Guid> attachedIds) =>
    [
        .. Skills!.Where(
            x => (_filter == ListFilter.All || attachedIds.Contains(x.Id))
                 && (string.IsNullOrEmpty(_searchText)
                     || x.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
                     || x.Description?.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase) == true)
        )
    ];

    private void OnSearchChanged(string value)
    {
        _searchText = value;
        _page = 0;
    }

    private void OnFilterChanged(ListFilter value)
    {
        _filter = value;
        _page = 0;
    }

    private void ClearFilters()
    {
        _searchText = "";
        _filter = ListFilter.All;
        _page = 0;
    }

    private void OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        _page = 0;
    }

    private void Toggle(Guid skillId, bool attached)
    {
        Agent.SkillIds ??= [];
        Agent.SkillIds.Remove(skillId);

        if (attached)
        {
            Agent.SkillIds.Add(skillId);
        }
    }
}