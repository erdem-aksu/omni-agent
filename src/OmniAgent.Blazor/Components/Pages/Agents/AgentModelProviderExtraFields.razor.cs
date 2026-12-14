using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;
using Volo.Abp.Data;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentModelProviderExtraFields
{
    [Parameter, EditorRequired]
    public AgentModelConfigUpsertDto ModelConfig { get; set; } = null!;

    [Parameter]
    public AgentModelProviderDefinitionDto? Provider { get; set; }

    [Parameter]
    public AgentModelModality Modality { get; set; }

    private List<AgentModelProviderFieldDto> VisibleFields =>
        Provider?.Fields.Where(f => f.Modality == Modality).ToList() ?? [];

    private string GetFieldColumnClass(AgentModelProviderFieldDto field) =>
        field.Type == "string" && (field.MaxLength ?? 0) > 100 ? "md:col-span-12" : "md:col-span-4";

    private string? GetString(string name) => ModelConfig.GetProperty<string>(name);

    private int? GetInt(string name) => ModelConfig.GetProperty<int?>(name);

    private double? GetDouble(string name) => ModelConfig.GetProperty<double?>(name);

    private bool GetBool(string name) => ModelConfig.GetProperty<bool?>(name) ?? false;

    private EventCallback<string?> StringChanged(string name) =>
        EventCallback.Factory.Create<string?>(this, value => SetExtraProperty(name, value));

    private EventCallback<int?> IntChanged(string name) =>
        EventCallback.Factory.Create<int?>(this, value => SetExtraProperty(name, value));

    private EventCallback<double?> DoubleChanged(string name) =>
        EventCallback.Factory.Create<double?>(this, value => SetExtraProperty(name, value));

    private EventCallback<bool> BoolChanged(string name) =>
        EventCallback.Factory.Create<bool>(this, value => SetExtraProperty(name, value));

    private void SetExtraProperty(string propertyName, object? value) =>
        ModelConfig.SetProperty(propertyName, value, false);
}
