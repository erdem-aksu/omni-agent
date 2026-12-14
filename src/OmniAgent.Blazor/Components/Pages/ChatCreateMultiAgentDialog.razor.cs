using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Chats;

namespace OmniAgent.Blazor.Components.Pages;

public partial class ChatCreateMultiAgentDialog
{
    [Inject]
    private IChatSessionAppService ChatSessionAppService { get; set; } = null!;

    [Parameter]
    public List<ChatableAgentDto> Agents { get; set; } = [];

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private Guid CoordinatorId { get; set; }

    private bool SynthesizeWithCoordinator { get; set; }

    private List<ParticipantItem> ParticipantItems { get; set; } = [];

    private bool CanSave =>
        CoordinatorId != Guid.Empty
        && ParticipantItems.Any(x => x.IsSelected && x.Agent.Id != CoordinatorId);

    private class ParticipantItem
    {
        public ChatableAgentDto Agent { get; set; } = null!;

        public bool IsSelected { get; set; }
    }

    protected override void OnParametersSet()
    {
        ParticipantItems = Agents.Select(x => new ParticipantItem { Agent = x }).ToList();

        if (CoordinatorId == Guid.Empty && Agents.Count > 0)
        {
            CoordinatorId = Agents[0].Id;
        }
    }

    private void CancelClick() => MudDialog.Cancel();

    private async Task SaveClick()
    {
        try
        {
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto
            {
                AgentId = CoordinatorId,
                Mode = ChatSessionMode.Multi,
                SynthesizeWithCoordinator = SynthesizeWithCoordinator,
                ParticipantAgentIds = ParticipantItems
                    .Where(x => x.IsSelected && x.Agent.Id != CoordinatorId)
                    .Select(x => x.Agent.Id)
                    .ToList()
            });

            MudDialog.Close(session.Id);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}