using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Components;
using OmniAgent.Data;
using OmniAgent.ObjectExtending;
using Volo.Abp.Data;

namespace OmniAgent.Blazor.Components.Shared.ObjectExtending;

public partial class ExtensionProperties<TEntityType> where TEntityType : IHasExtraProperties
{
    [Parameter]
    public TEntityType Entity { get; set; } = default!;

    [Parameter]
    public FluentValidator<TEntityType> ValidatorRef { get; set; } = null!;

    private NameValueDto<object>? GetSelectedEnumItem(List<NameValueDto<object>> items, string propertyName)
    {
        var currentValue = Entity.ExtraProperties.GetValueOrDefault(propertyName);
        return items.FirstOrDefault(item => Equals(item.Value, currentValue));
    }

    private TimeSpan? GetTimeValue(string propertyName) =>
        Entity.ExtraProperties.GetPropertyAs<DateTime?>(propertyName)?.TimeOfDay;

    private void SetTimeValue(string propertyName, TimeSpan? value)
    {
        if (value.HasValue)
        {
            Entity.ExtraProperties.SetProperty(propertyName, DateTime.Today.Add(value.Value));
        }
        else
        {
            DateTime? dateValue = null;
            Entity.ExtraProperties.SetProperty(propertyName, dateValue);
        }
    }

    private EventCallback<TimeSpan?> OnTimeChanged(string propertyName) =>
        EventCallback.Factory.Create<TimeSpan?>(this, o => SetTimeValue(propertyName, o));

    private EventCallback<DateTime?> OnDateChanged(string propertyName) =>
        EventCallback.Factory.Create<DateTime?>(this, o => Entity.ExtraProperties.SetProperty(propertyName, o));

    private EventCallback<bool> OnBoolChanged(string propertyName) =>
        EventCallback.Factory.Create<bool>(this, o => Entity.ExtraProperties.SetProperty(propertyName, o));

    private EventCallback<double?> OnNumberChanged(string propertyName) =>
        EventCallback.Factory.Create<double?>(this, o => Entity.ExtraProperties.SetProperty(propertyName, o));
}