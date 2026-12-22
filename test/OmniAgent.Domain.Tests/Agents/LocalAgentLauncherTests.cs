using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OmniAgent.Agents.Jobs;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Agents;

public class LocalAgentLauncherTests : OmniAgentDomainTestBase
{
    [Fact]
    public void Start_Should_Issue_A_Node_Token_When_The_Stored_One_Cannot_Be_Decrypted()
    {
        var encryptionService = ServiceProvider.GetRequiredService<IStringEncryptionService>();
        using var launcher = CreateLauncher();
        var agent = CreateAgent();

        agent.Node.Token = "not-an-encrypted-token";
        agent.Node.TokenHash = "stale";

        launcher.TryStart(agent).ShouldBeTrue();
        launcher.TryStop(agent.Id);

        agent.Node.TokenHash.ShouldNotBe("stale");
        encryptionService.Decrypt(agent.Node.Token).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Exited_Worker_Should_Not_Untrack_The_Process_That_Replaced_It()
    {
        using var launcher = CreateLauncher();
        using var exited = StartAndWaitForExit();
        using var replacement = Process.GetCurrentProcess();
        var agentId = Guid.NewGuid();

        launcher.TrackWorker(agentId, "agent", replacement);
        launcher.OnWorkerExited(agentId, "agent", exited);

        launcher.HasTrackedWorker(agentId).ShouldBeTrue();
    }

    private LocalAgentLauncher CreateLauncher()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["LocalAgentLauncher:Enabled"] = "true",
                    ["LocalAgentLauncher:ExecutablePath"] = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
                }
            )
            .Build();

        return new LocalAgentLauncher(
            configuration,
            NullLogger<LocalAgentLauncher>.Instance,
            ServiceProvider.GetRequiredService<IStringEncryptionService>()
        );
    }

    private static Agent CreateAgent() =>
        new(Guid.NewGuid())
        {
            Name = "agent",
            Version = "latest",
            Node = new Node(Guid.NewGuid()) { Name = "node", Kind = NodeKind.LocalWorker }
        };

    private static Process StartAndWaitForExit()
    {
        var (fileName, arguments) = OperatingSystem.IsWindows()
            ? ("cmd.exe", "/c exit")
            : ("/bin/true", string.Empty);

        var process = Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = false })!;
        process.WaitForExit();

        return process;
    }
}