using System;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace OmniAgent.Agents.Jobs;

public static class DockerClientExtensions
{
    public static async Task StopAgentContainerAsync(this IDockerClient dockerClient, Guid agentId)
    {
        try
        {
            await dockerClient.Containers.StopContainerAsync($"omni-agent-{agentId}", new ContainerStopParameters());
        }
        catch (DockerApiException)
        {
            // ignore
        }
    }
}