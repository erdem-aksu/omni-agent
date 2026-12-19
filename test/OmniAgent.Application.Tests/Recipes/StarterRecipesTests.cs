using System;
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

    [Fact]
    public void Starter_Recipes_Should_Cover_Scheduled_And_FileWatcher_Triggers()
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
        automationTypes.ShouldContain(AutomationType.FileWatcher);
    }
}