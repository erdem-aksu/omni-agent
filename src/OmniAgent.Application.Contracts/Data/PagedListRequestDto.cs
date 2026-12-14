using System;

namespace OmniAgent.Data;

public class PagedListRequestDto
{
    public static int DefaultPageSize { get; set; } = 10;

    public static int MaxPageSize { get; set; } = 100;

    public int PageIndex
    {
        get;
        set => field = Math.Max(value, 0);
    }

    public int PageSize
    {
        get;
        set => field = Math.Clamp(value, 1, MaxPageSize);
    } = DefaultPageSize;

    public string? Search { get; set; }

    public string? OrderBy { get; set; }
}