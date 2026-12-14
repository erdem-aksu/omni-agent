using System;
using System.Net;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Jobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Nodes;

public class DockerNodeContainerRemover : INodeContainerRemover, ITransientDependency
{
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly ILogger<DockerNodeContainerRemover> _logger;

    public DockerNodeContainerRemover(
        IStringEncryptionService stringEncryptionService,
        ILogger<DockerNodeContainerRemover> logger)
    {
        _stringEncryptionService = stringEncryptionService;
        _logger = logger;
    }

    public async Task<bool> TryRemoveAsync(Node node, Guid agentId)
    {
        try
        {
            using var dockerClient = NodeDockerClientFactory.CreateClient(node, _stringEncryptionService);

            await dockerClient.Containers.RemoveContainerAsync(
                $"omni-agent-{agentId}",
                new ContainerRemoveParameters
                {
                    Force = true
                }
            );

            return true;
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not confirm removal of agent {AgentId} from node {NodeId}", agentId, node.Id);
            return false;
        }
    }
}