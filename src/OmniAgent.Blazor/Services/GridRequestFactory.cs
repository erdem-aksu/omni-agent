using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MudBlazor;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using static OmniAgent.Data.GridPagedResultRequestDto;

namespace OmniAgent.Blazor.Services;

public class GridRequestFactory(UserTimeZoneState userTimeZone) : IScopedDependency
{
    public GridPagedResultRequestDto Create<T>(
        MudDataGrid<T> grid,
        GridState<T> state,
        IReadOnlyDictionary<string, string>? fieldMap = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        var ignoreCase = grid.FilterCaseSensitivity == DataGridFilterCaseSensitivity.CaseInsensitive;

        return new GridPagedResultRequestDto
        {
            Skip = state.Page * state.PageSize,
            Top = state.PageSize,
            Filters = state.FilterDefinitions
                .OfType<FilterDefinition<T>>()
                .Select(filter => new GridFilterDescriptor
                {
                    Property = MapField(GetFilterField(filter), fieldMap),
                    FilterValue = FormatFilterValue(filter.Value),
                    FilterOperator = MapDetailedOperator(filter.Operator?.ToString() ?? string.Empty, ignoreCase)
                })
                .ToList(),
            Sorts = state.SortDefinitions
                .Select(definition => new GridSortDescriptor
                {
                    Property = MapField(definition.SortBy, fieldMap),
                    SortOrder = definition.Descending ? GridSortOrder.Descending : GridSortOrder.Ascending
                })
                .ToList()
        };
    }

    public TResult Create<T, TResult>(
        MudDataGrid<T> grid,
        GridState<T> state,
        Func<GridPagedResultRequestDto, TResult> create)
        where TResult : GridPagedResultRequestDto
    {
        ArgumentNullException.ThrowIfNull(create);

        var dto = Create(grid, state);
        var result = create(dto);

        result.Skip = dto.Skip;
        result.Top = dto.Top;
        result.Filters = dto.Filters;
        result.Sorts = dto.Sorts;
        result.Export = dto.Export;
        result.SelectedItems = dto.SelectedItems;

        return result;
    }

    private string? FormatFilterValue(object? value) =>
        value is DateTime date
            ? userTimeZone.ToUtc(date).ToString("O", CultureInfo.InvariantCulture)
            : value?.ToString();

    private static string GetFilterField<T>(FilterDefinition<T> filter) =>
        filter.Column?.PropertyName ?? filter.Title ?? string.Empty;

    private static GridFilterOperator MapDetailedOperator(string mudOperator, bool ignoreCase) => mudOperator switch
    {
        // MudBlazor 9: FilterOperator nested static classes expose const string values
        // (e.g. FilterOperator.String.Contains == "contains"), and FilterDefinition.Operator is that string.
        // GridState does not carry FilterCaseSensitivity, so it is read from the grid:
        // CaseInsensitive (OrdinalIgnoreCase) -> ignore-case operators, Default (Ordinal) -> plain operators.
        "not contains" => GridFilterOperator.DoesNotContain,
        "contains" => ignoreCase ? GridFilterOperator.ContainsIgnoreCase : GridFilterOperator.Contains,
        "starts with" => ignoreCase ? GridFilterOperator.StartsWithIgnoreCase : GridFilterOperator.StartsWith,
        "ends with" => ignoreCase ? GridFilterOperator.EndsWithIgnoreCase : GridFilterOperator.EndsWith,
        "is not empty" => GridFilterOperator.IsNotEmpty,
        "is empty" => GridFilterOperator.IsEmpty,
        "equals" or "=" or "is" => ignoreCase ? GridFilterOperator.EqualsIgnoreCase : GridFilterOperator.Equals,
        "not equals" or "!=" or "is not" => ignoreCase ? GridFilterOperator.NotEqualsIgnoreCase : GridFilterOperator.NotEquals,
        ">=" or "is on or after" => GridFilterOperator.GreaterThanOrEquals,
        "<=" or "is on or before" => GridFilterOperator.LessThanOrEquals,
        ">" or "is after" => GridFilterOperator.GreaterThan,
        "<" or "is before" => GridFilterOperator.LessThan,
        "is any of" => GridFilterOperator.In,
        _ => GridFilterOperator.Equals
    };

    private static string MapField(string? field, IReadOnlyDictionary<string, string>? fieldMap) =>
        fieldMap is not null && field is not null && fieldMap.TryGetValue(field, out var mapped) ? mapped : field ?? string.Empty;
}