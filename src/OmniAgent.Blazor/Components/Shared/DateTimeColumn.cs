using System;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Blazor.Services;

namespace OmniAgent.Blazor.Components.Shared;

public class DateTimeColumn<T> : PropertyColumn<T, DateTime>
{
    [Inject]
    private UserTimeZoneState UserTimeZone { get; set; } = null!;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var getter = Property.Compile();
        CellTemplate ??= context => builder => builder.AddContent(
            0,
            UserTimeZone.ToLocal(getter(context.Item)).ToString(Format ?? "g", CultureInfo.CurrentCulture)
        );
    }
}