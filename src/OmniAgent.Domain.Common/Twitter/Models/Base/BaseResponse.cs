using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace OmniAgent.Twitter.Models.Base;

public class BaseResponse<T> where T : class
{
    public T? Data { get; set; }

    public List<ProblemResponse> Errors { get; set; } = [];

    public Expansions Includes { get; set; } = new();

    public JObject? Meta { get; set; }
}