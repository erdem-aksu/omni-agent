using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Recipes;

public class StarterRecipesTests
{
    internal static string FindRecipesDirectory()
    {
        var outputDirectory = Path.Combine(AppContext.BaseDirectory, "Recipes");
        if (Directory.Exists(outputDirectory) && Directory.EnumerateFiles(outputDirectory, "*.recipe.json").Any())
        {
            return outputDirectory;
        }

        var roots = new[] { AppContext.BaseDirectory, Environment.CurrentDirectory };
        foreach (var root in roots)
        {
            var directory = new DirectoryInfo(root);
            while (directory != null)
            {
                var candidate = Path.Combine(directory.FullName, "src", "OmniAgent.Domain", "Agents", "Seeding", "Recipes");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(directory.FullName, "OmniAgent.slnx")))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository recipes folder.");
    }

    [Fact]
    public void Starter_Recipes_Should_Be_Valid_Importable_Recipes()
    {
        var recipesDirectory = FindRecipesDirectory();
        var files = Directory.GetFiles(recipesDirectory, "*.recipe.json");
        files.Length.ShouldBeGreaterThanOrEqualTo(4);

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        foreach (var file in files)
        {
            var recipe = JsonSerializer.Deserialize<AutomationRecipeDto>(File.ReadAllText(file), options);

            recipe.ShouldNotBeNull();
            recipe!.Format.ShouldBe(AutomationRecipeDto.RecipeFormat);
            recipe.Version.ShouldBeLessThanOrEqualTo(AutomationRecipeDto.SupportedVersion);
            recipe.Agent.Name.ShouldNotBeNullOrWhiteSpace();
            recipe.Agent.Automations.ShouldNotBeEmpty();
            recipe.Agent.ModelConfig.ApiKey.ShouldBeNull();

            foreach (var automation in recipe.Agent.Automations)
            {
                automation.ApiKey.ShouldBeNull();
                automation.Name.ShouldNotBeNullOrWhiteSpace();

                foreach (var step in automation.Steps)
                {
                    step.ExecutionType.ShouldBe(AutomationStepExecutionType.AIAssisted);
                }
            }

            foreach (var plugin in recipe.Agent.Plugins)
            {
                plugin.PluginName.ShouldNotBeNullOrWhiteSpace();
            }
        }
    }

    [Fact]
    public void Job_Application_Assistant_Should_Require_Approval_For_Browser_Interaction()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var recipe = JsonSerializer.Deserialize<AutomationRecipeDto>(
            File.ReadAllText(Path.Combine(FindRecipesDirectory(), "linkedin-job-assistant.recipe.json")),
            options
        )!;
        var browser = recipe.Agent.Plugins.Single(x => x.PluginName == "Browser");

        AgentPluginToolApproval.IsRequired(browser.Configuration, "BrowserClick", false).ShouldBeTrue();
        AgentPluginToolApproval.IsRequired(browser.Configuration, "BrowserFill", false).ShouldBeTrue();
        AgentPluginToolApproval.IsRequired(browser.Configuration, "BrowserNavigate", false).ShouldBeFalse();
    }

    [Theory]
    [InlineData("github-issue-triage.recipe.json", "UserContext.Action == \"opened\"")]
    [InlineData("gitlab-merge-request-review.recipe.json", "UserContext.ObjectKind == \"merge_request\"")]
    [InlineData("github-release-notes.recipe.json", "UserContext.Action == \"published\"")]
    public void Webhook_Starter_Recipes_Should_Be_Valid_And_Require_Approval_For_Outward_Actions(string fileName, string firstCondition)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var recipe = JsonSerializer.Deserialize<AutomationRecipeDto>(
            File.ReadAllText(Path.Combine(FindRecipesDirectory(), fileName)),
            options
        )!;

        recipe.Format.ShouldBe(AutomationRecipeDto.RecipeFormat);
        recipe.Agent.Name.Length.ShouldBeLessThanOrEqualTo(100);
        recipe.Agent.Description!.Length.ShouldBeLessThanOrEqualTo(500);
        recipe.Agent.McpServers.ShouldAllBe(x => x.ApprovalMode == McpToolApprovalMode.Destructive);

        var automation = recipe.Agent.Automations.Single();
        automation.Type.ShouldBe(AutomationType.Api);
        automation.Steps[0].Condition.ShouldBe(firstCondition);
        foreach (var step in automation.Steps.Where(x => !string.IsNullOrWhiteSpace(x.Condition)))
        {
            step.IsConditionAIAssisted.ShouldBeFalse();
            step.Condition!.Length.ShouldBeLessThanOrEqualTo(500);
            AutomationConditionExpression.IsValid(step.Condition).ShouldBeTrue(step.Condition);
        }

        var telegram = recipe.Agent.Plugins.Single(x => x.PluginName == "Telegram");
        AgentPluginToolApproval.IsRequired(telegram.Configuration, "SendMessage", false).ShouldBeTrue();
    }

    [Fact]
    public void Starter_Recipes_Should_Cover_Scheduled_And_Event_Triggers()
    {
        var recipesDirectory = FindRecipesDirectory();
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        var automationTypes = Directory.GetFiles(recipesDirectory, "*.recipe.json")
            .Select(f => JsonSerializer.Deserialize<AutomationRecipeDto>(File.ReadAllText(f), options)!)
            .SelectMany(r => r.Agent.Automations)
            .Select(g => g.Type)
            .Distinct()
            .ToList();

        automationTypes.ShouldContain(AutomationType.Scheduled);
        automationTypes.ShouldContain(AutomationType.EventTriggered);
    }

    [Fact]
    public void Folder_Organizer_Should_Watch_Files_Through_The_FileSystem_Plugin_Event()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var recipe = JsonSerializer.Deserialize<AutomationRecipeDto>(
            File.ReadAllText(Path.Combine(FindRecipesDirectory(), "folder-organizer.recipe.json")),
            options
        )!;

        var automation = recipe.Agent.Automations.Single();
        automation.Type.ShouldBe(AutomationType.EventTriggered);
        automation.TriggerEventName.ShouldBe("FileChanged");

        var fileSystem = recipe.Agent.Plugins.Single(x => x.PluginName == "FileSystem");
        var allowedRoots = fileSystem.Configuration.GetValueOrDefaultAs<List<string>>("AllowedRoots")!;
        var watchPaths = fileSystem.Configuration.GetValueOrDefaultAs<List<string>>("WatchPaths")!;

        watchPaths.ShouldNotBeEmpty();
        watchPaths.ShouldAllBe(watchPath => allowedRoots.Any(root => watchPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)));
    }
}