using System.IO.Hashing;
using System.Linq;
using System.Text;
using Hangfire.Common;
using OmniAgent.Extensions;

namespace OmniAgent.BackgroundJobs;

public static class JobFingerprint
{
    public static string Get(Job job, string? resource, bool isSharedResource = false)
    {
        var parameters = string.Empty;

        if (!string.IsNullOrEmpty(resource))
        {
            parameters = job.Args.FirstOrDefault().ToKeyValueString().Aggregate(
                resource,
                (current, arg) => current.Replace($"{{{arg.Key}}}", arg.Value?.ToString())
            );
        }

        string payload;

        if (isSharedResource)
        {
            payload = parameters;
        }
        else if (job.Type == null || job.Method == null)
        {
            return string.Empty;
        }
        else
        {
            payload = $"{job.Type.FullName}.{job.Method.Name}.{parameters}";
        }

        return string.Concat(XxHash64.Hash(Encoding.UTF8.GetBytes(payload)).Select(x => x.ToString("X2")));
    }
}