using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentContainerLogsTab
{
    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    private string _logs = string.Empty;

    private int _tail = 200;

    private bool _loading;

    protected override Task OnInitializedAsync() => LoadAsync();

    private Task OnTailChanged(int tail)
    {
        _tail = tail;
        return LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (!Agent.Id.HasValue)
        {
            return;
        }

        _loading = true;

        try
        {
            _logs = await AgentAppService.GetContainerLogsAsync(Agent.Id.Value, _tail);
        }
        catch (Exception e)
        {
            _logs = string.Empty;
            await HandleErrorAsync(e);
        }

        _loading = false;
    }
}