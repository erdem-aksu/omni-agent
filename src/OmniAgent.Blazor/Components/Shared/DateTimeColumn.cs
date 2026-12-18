using System;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Blazor.Services;
using OmniAgent.Clock;

namespace OmniAgent.Blazor.Components.Shared;

public class DateTimeColumn<T> : PropertyColumn<T, DateTime>
{
    [Inject]
    private AppStateManager AppStateManager { get; set; } = null!;

    [Inject]
    private DateTimeHelper DateTimeHelper { get; set; } = null!;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var getter = Property.Compile();
        CellTemplate ??= context => builder => builder.AddContent(
            0,
            DateTimeHelper.ConvertToTimeZone(getter(context.Item), AppStateManager.TimeZone)
                .ToString(Format ?? "g", CultureInfo.CurrentCulture)
        );
    }
}