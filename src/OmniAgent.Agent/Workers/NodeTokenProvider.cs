using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Nodes;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Workers;

public class NodeTokenProvider : ITransientDependency
{
    private readonly INodeAppService _nodeAppService;
    private readonly IConfiguration _configuration;

    public NodeTokenProvider(INodeAppService nodeAppService, IConfiguration configuration)
    {
        _nodeAppService = nodeAppService;
        _configuration = configuration;
    }

    public async Task<string?> GetAsync()
    {
        var token = _configuration["Agent:NodeToken"];
        var registrationToken = _configuration["Agent:NodeRegistrationToken"];

        if (!string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(registrationToken))
        {
            return token;
        }

        var path = _configuration["Agent:NodeTokenFile"];

        if (string.IsNullOrWhiteSpace(path))
        {
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniAgent", "node-token");
        }

        token = File.Exists(path) ? (await File.ReadAllTextAsync(path)).Trim() : await EnrollAsync(registrationToken, path);

        // Other readers of the setting, such as the approval gate, see the enrolled token too.
        _configuration["Agent:NodeToken"] = token;

        return token;
    }

    private async Task<string> EnrollAsync(string registrationToken, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        NodeEnrollResultDto result;
        try
        {
            result = await _nodeAppService.EnrollAsync(
                new NodeEnrollDto
                {
                    RegistrationToken = registrationToken,
                    Name = _configuration["Agent:NodeName"] ?? Environment.MachineName
                }
            );
        }
        catch when (File.Exists(path))
        {
            // Another worker on this machine enrolled first.
            return (await File.ReadAllTextAsync(path)).Trim();
        }

        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };

        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        await using var writer = new StreamWriter(path, options);
        await writer.WriteAsync(result.Token);

        return result.Token;
    }
}