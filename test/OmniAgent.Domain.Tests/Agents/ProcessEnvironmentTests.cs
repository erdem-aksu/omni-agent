using System;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class ProcessEnvironmentTests
{
    private const string SecretName = "OA_TEST_SECRET_VARIABLE";
    private const string SecretValue = "hunter2-secret";

    [Fact]
    public void BuildEnvironment_Should_Only_Contain_Allowed_Variables()
    {
        using var _ = SetVariable(SecretName, SecretValue);
        using var allowed = SetVariable("OA_TEST_ALLOWED_VARIABLE", "ok");
        var options = new ProcessEnvironmentOptions { AllowedVariables = ["OA_TEST_ALLOWED_VARIABLE", "OA_TEST_PREFIX_*"] };
        using var prefixed = SetVariable("OA_TEST_PREFIX_ONE", "one");

        var environment = options.BuildEnvironment();

        environment.Keys.OrderBy(x => x).ShouldBe(["OA_TEST_ALLOWED_VARIABLE", "OA_TEST_PREFIX_ONE"]);
    }

    [Fact]
    public void Defaults_Should_Keep_Path_And_Drop_Secrets()
    {
        using var _ = SetVariable(SecretName, SecretValue);
        using var worker = SetVariable("Agent__ClientToken", SecretValue);
        using var identity = SetVariable("IdentityClients__Default__ClientSecret", SecretValue);

        var environment = new ProcessEnvironmentOptions().BuildEnvironment();

        environment.Keys.ShouldContain("PATH");
        environment.Keys.ShouldNotContain(SecretName);
        environment.Keys.ShouldNotContain("Agent__ClientToken");
        environment.Keys.ShouldNotContain("IdentityClients__Default__ClientSecret");
    }

    [Fact]
    public async Task LocalProcessRunner_Should_Not_Pass_Secrets_To_The_Child_Process()
    {
        using var _ = SetVariable(SecretName, SecretValue);
        var (fileName, arguments) = OperatingSystem.IsWindows()
            ? ("cmd.exe", new[] { "/c", "set" })
            : ("/usr/bin/env", Array.Empty<string>());

        var output = await LocalProcessRunner.RunAsync(
            fileName,
            arguments,
            null,
            TimeSpan.FromSeconds(30),
            new ProcessEnvironmentOptions()
        );

        output.ShouldStartWith("Exit code: 0");
        output.ShouldNotContain(SecretValue);
        output.ShouldContain("PATH", Case.Insensitive);
    }

    private static IDisposable SetVariable(string name, string value)
    {
        Environment.SetEnvironmentVariable(name, value);

        return new Reset(name);
    }

    private sealed class Reset(string name) : IDisposable
    {
        public void Dispose() => Environment.SetEnvironmentVariable(name, null);
    }
}