using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentSkillProposalModal
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentSkillProposalDto Proposal { get; set; } = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private List<(string Path, string? Before, string? After)> Files { get; set; } = [];

    private bool Busy { get; set; }

    protected override void OnInitialized()
    {
        var before = Proposal.Current?.Files.ToDictionary(x => x.Path, x => x.Content) ?? [];
        var after = Proposal.Proposed.Files.ToDictionary(x => x.Path, x => x.Content);

        Files = before.Keys.Union(after.Keys)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Select(x => (x, before.GetValueOrDefault(x), after.GetValueOrDefault(x)))
            .ToList();
    }

    private Task ApproveClick(MouseEventArgs _args) =>
        DecideAsync(() => AgentSkillAppService.ApproveProposalAsync(Proposal.Id, Proposal.SkillConcurrencyStamp));

    private Task RejectClick(MouseEventArgs _args) => DecideAsync(() => AgentSkillAppService.RejectProposalAsync(Proposal.Id));

    private async Task DecideAsync(Func<Task> decide)
    {
        Busy = true;

        try
        {
            await decide();

            MudDialog.Close(DialogResult.Ok<object?>(true));
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        Busy = false;
    }

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}