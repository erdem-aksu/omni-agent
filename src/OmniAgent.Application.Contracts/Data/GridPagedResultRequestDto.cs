using System;
using System.Collections.Generic;

namespace OmniAgent.Data;

public class GridPagedResultRequestDto
{
    public int? Skip { get; set; }

    public int? Top { get; set; }

    public List<GridFilterDescriptor> Filters { get; set; } = [];

    public List<GridSortDescriptor> Sorts { get; set; } = [];

    public bool Export { get; set; }

    public List<Guid>? SelectedItems { get; set; }

    public class GridFilterDescriptor
    {
        public string Property { get; set; } = null!;

        public string? FilterValue { get; set; }

        public GridFilterOperator FilterOperator { get; set; }
    }

    public class GridSortDescriptor
    {
        public string Property { get; set; } = null!;

        public GridSortOrder? SortOrder { get; set; }
    }

    public enum GridFilterOperator
    {
        Equals,
        NotEquals,
        LessThan,
        LessThanOrEquals,
        GreaterThan,
        GreaterThanOrEquals,
        Contains,
        StartsWith,
        EndsWith,
        DoesNotContain,
        In,
        NotIn,
        IsNull,
        IsEmpty,
        IsNotNull,
        IsNotEmpty,
        ContainsIgnoreCase,
        StartsWithIgnoreCase,
        EndsWithIgnoreCase,
        EqualsIgnoreCase,
        NotEqualsIgnoreCase
    }

    public enum GridSortOrder
    {
        Ascending,
        Descending
    }
}