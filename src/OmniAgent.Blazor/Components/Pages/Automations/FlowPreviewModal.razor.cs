using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class FlowPreviewModal
{
    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    [Parameter]
    public List<List<AutomationStepUpsertDto>> Layers { get; set; } = [];

    [Parameter]
    public List<(AutomationStepUpsertDto From, AutomationStepUpsertDto To)> Edges { get; set; } = [];

    [Parameter]
    public HashSet<int> ExpandedStepOrders { get; set; } = [];

    private int? _hoveredOrder;

    private void CancelClick() => MudDialog.Cancel();

    private void OnNodeClicked(AutomationStepUpsertDto step) =>
        MudDialog.Close(DialogResult.Ok<object?>(step.Order));

    private void OnNodeMouseEnter(AutomationStepUpsertDto step) => _hoveredOrder = step.Order;

    private void OnNodeMouseLeave(AutomationStepUpsertDto step)
    {
        if (_hoveredOrder == step.Order)
        {
            _hoveredOrder = null;
        }
    }

    private string GetStepTitle(AutomationStepUpsertDto step) =>
        string.IsNullOrWhiteSpace(step.Name) ? L["UnnamedStep"].Value : step.Name;

    private string GetPreviewStepTitle(AutomationStepUpsertDto step)
    {
        var title = GetStepTitle(step);
        return title.Length <= 22 ? title : $"{title[..22]}…";
    }

    private bool IsRelated(AutomationStepUpsertDto step) =>
        _hoveredOrder is { } hoveredOrder
        && (step.Order == hoveredOrder
            || Edges.Any(e => (e.From.Order == hoveredOrder && ReferenceEquals(e.To, step))
                               || (e.To.Order == hoveredOrder && ReferenceEquals(e.From, step))));
}