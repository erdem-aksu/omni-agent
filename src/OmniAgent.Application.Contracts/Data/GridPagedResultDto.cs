using System.Collections.Generic;

namespace OmniAgent.Data;

public class GridPagedResultDto<T>
{
    public List<T> Data { get; set; } = null!;

    public int Total { get; set; }
}