using System.Collections.Generic;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using DynamicExpresso;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Recipes;

public class ConnectorStarterRecipesTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private static readonly string[] ConnectorStarterFiles =
    [
        "inbox-triage.recipe.json",
        "github-pr-review.recipe.json",
        "ci-failure-analysis.recipe.json",
        "weekly-sql-report.recipe.json",
        "dependency-cve-scan.recipe.json"
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static IEnumerable<AutomationRecipeDto> LoadAll() =>
        Directory.GetFiles(StarterRecipesTests.FindRecipesDirectory(), "*.recipe.json")
            .Select(x => JsonSerializer.Deserialize<AutomationRecipeDto>(File.ReadAllText(x), Options)!);

    private static IEnumerable<AutomationRecipeDto> LoadConnectorStarters() => ConnectorStarterFiles.Select(Load);

    private static AutomationRecipeDto Load(string fileName) =>
        JsonSerializer.Deserialize<AutomationRecipeDto>(
            File.ReadAllText(Path.Combine(StarterRecipesTests.FindRecipesDirectory(), fileName)),
            Options
        )!;

    private static bool Evaluate(
        string condition,
        Dictionary<string, string?>? userContext = null,
        Dictionary<string, string?>? eventData = null,
        params int[] succeededSteps)
    {
        var interpreter = new Interpreter().EnableAssignment(AssignmentOperators.None);

        var stepResults = new ExpandoObject();
        foreach (var step in succeededSteps)
        {
            ((IDictionary<string, object?>) stepResults).Add($"Step{step}", new { Success = true, Result = "ok", ErrorMessage = (string?) null, Duration = 1d });
        }

        interpreter.SetVariable("StepResults", stepResults);
        interpreter.SetVariable("UserContext", ToExpando(userContext));
        interpreter.SetVariable("EventData", ToExpando(eventData));
        interpreter.SetVariable("EventName", (string?) null);
        interpreter.SetVariable("Automation", new { Name = "a", Description = "d" });
        interpreter.SetVariable("Agent", new { Name = "a", Description = "d" });

        try
        {
            return interpreter.Eval<bool>(condition);
        }
        catch
        {
            // ignore
            return false;
        }
    }

    private static ExpandoObject ToExpando(Dictionary<string, string?>? values)
    {
        var expando = new ExpandoObject();
        foreach (var (key, value) in values ?? [])
        {
            ((IDictionary<string, object?>) expando).Add(key, value);
        }

        return expando;
    }

    [Fact]
    public void Connector_Starters_Should_Be_Present()
    {
        var files = Directory.GetFiles(StarterRecipesTests.FindRecipesDirectory(), "*.recipe.json")
            .Select(Path.GetFileName)
            .ToList();

        foreach (var file in ConnectorStarterFiles)
        {
            files.ShouldContain(file);
        }
    }

    [Fact]
    public void Step_Dependencies_Should_Be_Consistent()
    {
        foreach (var recipe in LoadAll())
        {
            foreach (var automation in recipe.Agent.Automations)
            {
                var orders = automation.Steps.Select(x => x.Order).ToList();
                orders.Distinct().Count().ShouldBe(orders.Count, $"{recipe.Agent.Name}: duplicate step order");

                foreach (var step in automation.Steps)
                {
                    step.Name.ShouldNotBeNullOrWhiteSpace();
                    step.Dependencies.Distinct().Count().ShouldBe(step.Dependencies.Count);

                    foreach (var dependency in step.Dependencies)
                    {
                        orders.ShouldContain(dependency, $"{recipe.Agent.Name}/{step.Name}: unknown dependency {dependency}");
                        dependency.ShouldBeLessThan(step.Order, $"{recipe.Agent.Name}/{step.Name}: dependency must come earlier");
                    }
                }
            }
        }
    }

    [Fact]
    public void Conditions_Should_Be_Valid_Csharp_Or_Ai_Assisted()
    {
        var interpreter = new Interpreter().EnableAssignment(AssignmentOperators.None);
        interpreter.SetVariable("StepResults", new ExpandoObject());
        interpreter.SetVariable("UserContext", new ExpandoObject());
        interpreter.SetVariable("EventData", new ExpandoObject());
        interpreter.SetVariable("EventName", (string?) null);
        interpreter.SetVariable("Automation", new { Name = "a", Description = "d" });
        interpreter.SetVariable("Agent", new { Name = "a", Description = "d" });

        foreach (var recipe in LoadConnectorStarters())
        {
            foreach (var step in recipe.Agent.Automations.SelectMany(x => x.Steps))
            {
                if (string.IsNullOrWhiteSpace(step.Condition))
                {
                    step.IsConditionAIAssisted.ShouldBeFalse($"{recipe.Agent.Name}/{step.Name}: AI-assisted flag without a condition");
                    continue;
                }

                if (step.IsConditionAIAssisted)
                {
                    step.Condition.Trim().Split(' ').Length.ShouldBeGreaterThan(3, $"{recipe.Agent.Name}/{step.Name}: AI condition should be a sentence");
                    continue;
                }

                Should.NotThrow(() => interpreter.Parse(step.Condition), $"{recipe.Agent.Name}/{step.Name}: condition does not compile");
            }
        }
    }

    [Fact]
    public void Event_Triggered_Starters_Should_Use_An_Event_Of_One_Of_Their_Plugins()
    {
        var manager = GetRequiredService<AgentPluginManager>();

        foreach (var recipe in LoadConnectorStarters())
        {
            foreach (var automation in recipe.Agent.Automations.Where(x => x.Type == AutomationType.EventTriggered))
            {
                var events = recipe.Agent.Plugins
                    .SelectMany(x => manager.GetPluginDefinition(x.PluginName)?.EventDefinitions ?? [])
                    .Select(x => x.Name);

                events.ShouldContain(automation.TriggerEventName, $"{recipe.Agent.Name}: unknown event");
            }
        }
    }

    [Fact]
    public void Plugins_And_Configuration_Keys_Should_Exist()
    {
        var manager = GetRequiredService<AgentPluginManager>();

        foreach (var recipe in LoadConnectorStarters())
        {
            foreach (var plugin in recipe.Agent.Plugins)
            {
                var definition = manager.GetPluginDefinition(plugin.PluginName);

                definition.ShouldNotBeNull($"{recipe.Agent.Name}: unknown plugin {plugin.PluginName}");
                foreach (var key in plugin.Configuration.Keys)
                {
                    definition!.FieldDefinitions.Select(x => x.Name).ShouldContain(key, $"{recipe.Agent.Name}/{plugin.PluginName}: unknown setting {key}");
                }

                foreach (var field in definition.FieldDefinitions.Where(x => x.IsEncrypted))
                {
                    plugin.Configuration.ContainsKey(field.Name).ShouldBeFalse($"{recipe.Agent.Name}/{plugin.PluginName}: secret {field.Name} in a starter");
                }
            }
        }
    }

    [Fact]
    public void Starters_Should_Not_Weaken_Approval_Or_Ship_Secrets()
    {
        foreach (var recipe in LoadConnectorStarters())
        {
            foreach (var server in recipe.Agent.McpServers)
            {
                server.ApprovalMode.ShouldNotBe(McpToolApprovalMode.Never, $"{recipe.Agent.Name}/{server.Name}");
                (server.Headers ?? []).ShouldBeEmpty();
            }

            recipe.Agent.Automations.ShouldAllBe(x => string.IsNullOrEmpty(x.ApiKey));
        }
    }

    [Fact]
    public void Sql_Starter_Should_Be_Read_Only_And_Always_Ask_For_Approval()
    {
        var server = Load("weekly-sql-report.recipe.json").Agent.McpServers.ShouldHaveSingleItem();

        server.TransportType.ShouldBe(AgentMcpTransportType.Stdio);
        server.ApprovalMode.ShouldBe(McpToolApprovalMode.Always);
        server.Endpoint.ShouldContain("--access-mode=restricted");
        server.Endpoint.ShouldNotContain("unrestricted");
    }

    [Fact]
    public void Inbox_Starter_Should_Not_Send_Email_And_Should_Wire_The_Email_Event()
    {
        var recipe = Load("inbox-triage.recipe.json");
        var automation = recipe.Agent.Automations.ShouldHaveSingleItem();

        automation.Type.ShouldBe(AutomationType.EventTriggered);
        automation.TriggerEventName.ShouldBe("EmailReceived");
        recipe.Agent.Plugins.Single(x => x.PluginName == "Email").IsEnabled.ShouldBeFalse();
        automation.Steps.Select(x => x.Description + x.Name).ShouldAllBe(x => !x.Contains("SendEmail") && !x.Contains("ReplyToEmail"));

        var condition = automation.Steps[0].Condition!;
        Evaluate(condition, eventData: new Dictionary<string, string?> { ["BodyText"] = "hello" }).ShouldBeTrue();
        Evaluate(condition, eventData: new Dictionary<string, string?> { ["BodyText"] = "" }).ShouldBeFalse();
        Evaluate(condition, eventData: new Dictionary<string, string?> { ["BodyText"] = null }).ShouldBeFalse();

        Evaluate(automation.Steps[2].Condition!, succeededSteps: 2).ShouldBeTrue();
        Evaluate(automation.Steps[2].Condition!).ShouldBeFalse();
    }

    [Fact]
    public void Pull_Request_Starter_Should_Only_Review_Opened_Reopened_Or_Updated_Pull_Requests()
    {
        var automation = Load("github-pr-review.recipe.json").Agent.Automations.Single(x => x.Type == AutomationType.Api);
        var condition = automation.Steps[0].Condition!;

        foreach (var action in new[] { "opened", "reopened", "synchronize" })
        {
            Evaluate(condition, new Dictionary<string, string?> { ["Action"] = action }).ShouldBeTrue(action);
        }

        Evaluate(condition, new Dictionary<string, string?> { ["Action"] = "closed" }).ShouldBeFalse();
        Evaluate(condition, new Dictionary<string, string?> { ["Zen"] = "ping" }).ShouldBeFalse();
    }

    [Fact]
    public void Ci_Starter_Should_Gate_Every_Step_On_The_Failure_Check()
    {
        var steps = Load("ci-failure-analysis.recipe.json").Agent.Automations.Single().Steps;

        steps[0].IsConditionAIAssisted.ShouldBeTrue();
        steps.Skip(1).ShouldAllBe(x => !x.IsConditionAIAssisted && x.Condition!.StartsWith("StepResults.Step"));
        Evaluate(steps[1].Condition!).ShouldBeFalse();
        Evaluate(steps[1].Condition!, succeededSteps: 1).ShouldBeTrue();
    }

    [Fact]
    public void Dependency_Scan_Starter_Should_Only_Use_Allowlisted_Read_Only_Tools()
    {
        var recipe = Load("dependency-cve-scan.recipe.json");
        var process = recipe.Agent.Plugins.Single(x => x.PluginName == "Process");

        process.IsEnabled.ShouldBeFalse();
        process.Configuration.GetValueOrDefaultAs<List<string>>("AllowedCommands")!.Order().ShouldBe(["dotnet", "npm"]);
        recipe.Agent.Plugins.Select(x => x.PluginName).ShouldBe(["Git", "Process", "Telegram"], ignoreOrder: true);
    }
}