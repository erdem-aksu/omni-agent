using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentSkillImportModal
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private string? Url { get; set; }

    private List<AgentSkillPackageDto>? Packages { get; set; }

    private HashSet<AgentSkillPackageDto> Selected { get; } = [];

    private bool Busy { get; set; }

    private Task FetchClick(MouseEventArgs _args) => LoadPackagesAsync(() => AgentSkillAppService.PreviewGitHubAsync(Url!));

    private async Task OnZipSelected(InputFileChangeEventArgs args)
    {
        if (args.File.Size > AgentSkillLimits.MaxZipLength)
        {
            await Message.Error(L["AgentSkillTooLarge"]);
            return;
        }

        await LoadPackagesAsync(
            async () =>
            {
                await using var stream = args.File.OpenReadStream(AgentSkillLimits.MaxZipLength);
                using var content = new MemoryStream();
                await stream.CopyToAsync(content);

                return await AgentSkillAppService.PreviewZipAsync(content.ToArray());
            }
        );
    }

    private async Task LoadPackagesAsync(Func<Task<List<AgentSkillPackageDto>>> load)
    {
        Busy = true;
        Packages = null;
        Selected.Clear();

        try
        {
            Packages = await load();

            // A single skill is preselected; with several the user picks.
            if (Packages is [{ Error: null } single])
            {
                Selected.Add(single);
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        Busy = false;
    }

    private void Toggle(AgentSkillPackageDto package, bool selected)
    {
        if (selected)
        {
            Selected.Add(package);
        }
        else
        {
            Selected.Remove(package);
        }
    }

    private async Task ImportClick(MouseEventArgs _args)
    {
        Busy = true;

        try
        {
            await AgentSkillAppService.ImportAsync(Selected.ToList());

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