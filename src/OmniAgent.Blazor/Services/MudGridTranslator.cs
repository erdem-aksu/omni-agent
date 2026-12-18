using System;
using System.Collections.Generic;
using System.Linq;
using MudBlazor;
using OmniAgent.Data;
using static OmniAgent.Data.GridPagedResultRequestDto;

namespace OmniAgent.Blazor.Services;

public static class MudGridTranslator
{
    public static GridPagedResultRequestDto ToRequestDto<T>(
        GridState<T> state,
        IReadOnlyDictionary<string, string>? fieldMap = null,
        bool ignoreCase = true,
        Func<DateTime, DateTime>? localToUtc = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        var sortDefinitions = state.SortDefinitions.ToList();
        var filterDefinitions = GetFilterDefinitions(state);
        var (filters, sorts) = BuildDescriptors(filterDefinitions, sortDefinitions, fieldMap, ignoreCase, localToUtc);

        return new GridPagedResultRequestDto
        {
            Skip = state.Page * state.PageSize,
            Top = state.PageSize,
            Filters = filters,
            Sorts = sorts
        };
    }

    public static TResult ToRequestDto<T, TResult>(
        GridState<T> state,
        Func<GridPagedResultRequestDto, TResult> create,
        IReadOnlyDictionary<string, string>? fieldMap = null,
        bool ignoreCase = true,
        Func<DateTime, DateTime>? localToUtc = null)
        where TResult : GridPagedResultRequestDto
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(create);

        var dto = ToRequestDto(state, fieldMap, ignoreCase, localToUtc);
        var result = create(dto);

        result.Skip = dto.Skip;
        result.Top = dto.Top;
        result.Filters = dto.Filters;
        result.Sorts = dto.Sorts;
        result.Export = dto.Export;
        result.SelectedItems = dto.SelectedItems;

        return result;
    }

    private static (List<GridFilterDescriptor> Filters, List<GridSortDescriptor> Sorts) BuildDescriptors<T>(
        IReadOnlyCollection<FilterDefinition<T>> filterDefinitions,
        IReadOnlyCollection<SortDefinition<T>> sortDefinitions,
        IReadOnlyDictionary<string, string>? fieldMap,
        bool ignoreCase,
        Func<DateTime, DateTime>? localToUtc)
    {
        var filters = filterDefinitions
            .Select(filter => new GridFilterDescriptor
            {
                Property = MapField(GetFilterField(filter), fieldMap),
                FilterValue = (filter.Value is DateTime date && localToUtc != null ? localToUtc(date) : filter.Value)?.ToString(),
                FilterOperator = MapDetailedOperator(filter.Operator?.ToString() ?? string.Empty, ignoreCase)
            })
            .ToList();

        var sorts = sortDefinitions
            .Select(definition => new GridSortDescriptor
            {
                Property = MapField(definition.SortBy, fieldMap),
                SortOrder = definition.Descending ? GridSortOrder.Descending : GridSortOrder.Ascending
            })
            .ToList();

        return (filters, sorts);
    }

    private static List<FilterDefinition<T>> GetFilterDefinitions<T>(GridState<T> state) =>
        state.FilterDefinitions.OfType<FilterDefinition<T>>().ToList();

    private static string GetFilterField<T>(FilterDefinition<T> filter) =>
        filter.Column?.PropertyName ?? filter.Title ?? string.Empty;

    private static GridFilterOperator MapDetailedOperator(string mudOperator, bool ignoreCase) => mudOperator switch
    {
        // MudBlazor 9: FilterOperator nested static classes expose const string values
        // (e.g. FilterOperator.String.Contains == "contains"), and FilterDefinition.Operator is that string.
        // GridState does not carry FilterCaseSensitivity, so callers pass the grid's setting as ignoreCase:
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