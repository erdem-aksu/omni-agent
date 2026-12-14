using System;
using System.Collections.Generic;

namespace OmniAgent.Data;

public class PagedListDto<T>
{
    public int PageIndex { get; }

    public int PageSize { get; }

    public int TotalCount { get; }

    public int TotalPages { get; }

    public int IndexFrom { get; }

    public IReadOnlyList<T> Items { get; }

    public bool HasPreviousPage => PageIndex - IndexFrom > 0;

    public bool HasNextPage => PageIndex - IndexFrom + 1 < TotalPages;

    public PagedListDto()
    {
        Items = new List<T>();
    }

    public PagedListDto(IReadOnlyList<T> source, int totalCount, int pageSize, int pageIndex = 0, int indexFrom = 0)
    {
        if (indexFrom > pageIndex)
        {
            throw new ArgumentException(
                $"indexFrom: {indexFrom} > pageIndex: {pageIndex}, must indexFrom <= pageIndex"
            );
        }

        PageIndex = pageIndex;
        PageSize = pageSize;
        IndexFrom = indexFrom;
        TotalCount = totalCount;
        TotalPages = totalCount > 0 ? (int) Math.Ceiling(totalCount / (double) pageSize) : 0;
        Items = source;
    }
}