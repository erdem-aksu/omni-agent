using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using OmniAgent.Agents.Jobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Nodes;

public class DockerNodeContainerLogReader : INodeContainerLogReader, ITransientDependency
{
    private readonly IStringEncryptionService _stringEncryptionService;

    public DockerNodeContainerLogReader(IStringEncryptionService stringEncryptionService)
    {
        _stringEncryptionService = stringEncryptionService;
    }

    public async Task<string?> ReadAsync(Node node, Guid agentId, int tail)
    {
        try
        {
            using var dockerClient = NodeDockerClientFactory.CreateClient(node, _stringEncryptionService);

            var name = $"omni-agent-{agentId}";
            var container = await dockerClient.Containers.InspectContainerAsync(name);

            using var stream = await dockerClient.Containers.GetContainerLogsAsync(
                name,
                container.Config.Tty,
                new ContainerLogsParameters
                {
                    ShowStdout = true,
                    ShowStderr = true,
                    Tail = tail.ToString()
                }
            );

            var buffer = new byte[8192];
            using var output = new MemoryStream();

            while (true)
            {
                var result = await stream.ReadOutputAsync(buffer, 0, buffer.Length, default);

                if (result.EOF)
                {
                    break;
                }

                output.Write(buffer, 0, result.Count);
            }

            return Encoding.UTF8.GetString(output.GetBuffer(), 0, (int) output.Length);
        }
        catch (DockerContainerNotFoundException)
        {
            return null;
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}