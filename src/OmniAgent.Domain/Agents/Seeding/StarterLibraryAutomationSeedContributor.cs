using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Plugins;
using OmniAgent.Clock;
using OmniAgent.Data;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents.Seeding;

public class StarterLibraryAutomationSeedContributor : IDataSeedContributor, ITransientDependency
{
    private const string StarterFilePropertyName = "StarterFile";

    private static readonly JsonSerializerOptions RecipeJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IRepository<LibraryAutomation, Guid> _libraryAutomationRepository;
    private readonly IRepository<LibraryAutomationCategory, Guid> _categoryRepository;
    private readonly ILogger<StarterLibraryAutomationSeedContributor> _logger;
    private readonly IDataFilter<ISoftDelete> _softDeleteFilter;

    public StarterLibraryAutomationSeedContributor(
        IRepository<LibraryAutomation, Guid> libraryAutomationRepository,
        IRepository<LibraryAutomationCategory, Guid> categoryRepository,
        ILogger<StarterLibraryAutomationSeedContributor> logger,
        IDataFilter<ISoftDelete> softDeleteFilter)
    {
        _softDeleteFilter = softDeleteFilter;
        _libraryAutomationRepository = libraryAutomationRepository;
        _categoryRepository = categoryRepository;
        _logger = logger;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        try
        {
            // A starter the administrator deleted must not come back on the next start.
            using var includeDeleted = _softDeleteFilter.Disable();

            var query = (await _libraryAutomationRepository.GetQueryableAsync())
                .Where(x => x.UserId == null)
                .NotCacheable();

            var officialItems = await _libraryAutomationRepository.AsyncExecuter.ToListAsync(query);

            foreach (var (fileName, agent) in LoadStarterRecipes())
            {
                try
                {
                    await UpsertStarterAsync(fileName, agent, officialItems);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to seed starter automation from {FileName}", fileName);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed starter automations");
        }
    }

    private async Task UpsertStarterAsync(
        string fileName,
        RecipeAgent agent,
        List<LibraryAutomation> officialItems)
    {
        var matches = officialItems
            .Where(
                x => x.ExtraProperties.TryGetValue(StarterFilePropertyName, out var marker)
                     && string.Equals(GetStarterFileName(marker?.ToString() ?? ""), fileName, StringComparison.OrdinalIgnoreCase)
            )
            .OrderBy(x => x.IsDeleted)
            .ThenBy(x => x.CreationTime)
            .ToList();
        var existing = matches.FirstOrDefault();

        foreach (var duplicate in matches.Skip(1))
        {
            await _libraryAutomationRepository.HardDeleteAsync(duplicate);
            officialItems.Remove(duplicate);
        }

        var entity = existing ?? new LibraryAutomation(Guid.NewGuid());

        entity.Name = agent.Name;
        entity.Description = agent.Description;
        entity.LongDescription = null;
        entity.CategoryId = await EnsureAutomationCategoryIdAsync();
        entity.Status = LibraryAutomationStatus.Published;
        entity.IsVerified = true;
        entity.IsFeatured = false;
        entity.RejectionReason = null;
        entity.ThumbnailPath = null;
        entity.AgentBio = null;
        entity.UserId = null;
        entity.AgentId = null;
        entity.ModelConfig = ToModelConfig(agent.ModelConfig);
        entity.Automations = agent.Automations.Select(ToAutomation).ToList();
        entity.McpServers = agent.McpServers.Select(
                m => new LibraryAutomationMcpServer
                {
                    Name = m.Name,
                    Endpoint = m.Endpoint,
                    TransportType = m.TransportType,
                    ApprovalMode = m.ApprovalMode
                }
            )
            .ToList();
        entity.Plugins = agent.Plugins.Select(
                p => new LibraryAutomationPlugin
                {
                    PluginName = p.PluginName,
                    Configuration = p.Configuration
                }
            )
            .ToList();
        entity.ExtraProperties[StarterFilePropertyName] = fileName;

        if (existing == null)
        {
            officialItems.Add(await _libraryAutomationRepository.InsertAsync(entity));
        }
        else
        {
            await _libraryAutomationRepository.UpdateAsync(entity);
        }
    }

    private async Task<Guid> EnsureAutomationCategoryIdAsync()
    {
        var existing = await _categoryRepository.AsyncExecuter.ToListAsync(
            (await _categoryRepository.GetQueryableAsync())
            .Where(x => x.Slug == LibraryAutomationCategoryDefaults.AutomationSlug)
            .NotCacheable()
        );

        if (existing.Count > 0)
        {
            return existing[0].Id;
        }

        var category = LibraryAutomationCategoryDefaults.CreateAutomationCategory();
        return (await _categoryRepository.InsertAsync(category, autoSave: true)).Id;
    }

    private static LibraryAutomationModelConfig ToModelConfig(RecipeModelConfig dto) =>
        new()
        {
            Type = dto.Type,
            Model = dto.Model,
            MaxInputTokens = dto.MaxInputTokens,
            MaxOutputTokens = dto.MaxOutputTokens,
            ChatSystemPrompt = dto.ChatSystemPrompt,
            Temperature = dto.Temperature,
            TopP = dto.TopP,
            FrequencyPenalty = dto.FrequencyPenalty,
            PresencePenalty = dto.PresencePenalty,
            ImageType = dto.ImageType,
            ImageModel = dto.ImageModel,
            VideoType = dto.VideoType,
            VideoModel = dto.VideoModel,
            AudioType = dto.AudioType,
            AudioModel = dto.AudioModel,
            EmbeddingType = dto.EmbeddingType,
            EmbeddingModel = dto.EmbeddingModel,
            EmbeddingDimension = dto.EmbeddingDimension
        };

    private static LibraryAutomationEntry ToAutomation(RecipeAutomation dto) =>
        new()
        {
            Name = dto.Name,
            Description = dto.Description,
            Type = dto.Type,
            Priority = dto.Priority,
            Cron = dto.Cron,
            Interval = dto.Interval,
            StepMode = dto.StepMode,
            ContinueOnStepFailure = dto.ContinueOnStepFailure,
            MaxRetries = dto.MaxRetries,
            TriggerEventName = dto.TriggerEventName,
            WatchPath = dto.WatchPath,
            WatchFilter = dto.WatchFilter,
            WatchChangeTypes = dto.WatchChangeTypes,
            IncludeSubdirectories = dto.IncludeSubdirectories,
            Steps = dto.Steps.Select(
                    s => new LibraryAutomationEntryStep
                    {
                        Order = s.Order,
                        Name = s.Name,
                        Description = s.Description,
                        Action = s.Action,
                        Parameters = s.Parameters.Select(
                                p => new AutomationStepParameter
                                {
                                    Name = p.Name ?? string.Empty,
                                    Value = p.Value,
                                    IsTemplate = p.IsTemplate
                                }
                            )
                            .ToList(),
                        Dependencies = s.Dependencies,
                        ExecutionType = s.ExecutionType,
                        Condition = s.Condition,
                        IsConditionAIAssisted = s.IsConditionAIAssisted
                    }
                )
                .ToList()
        };

    private static string GetStarterFileName(string resourceName)
    {
        const string recipesSegment = ".Recipes.";
        var index = resourceName.LastIndexOf(recipesSegment, StringComparison.OrdinalIgnoreCase);

        return index >= 0 ? resourceName[(index + recipesSegment.Length)..] : Path.GetFileName(resourceName);
    }

    private static List<(string FileName, RecipeAgent Agent)> LoadStarterRecipes()
    {
        var recipes = new List<(string, RecipeAgent)>();
        var assembly = typeof(StarterLibraryAutomationSeedContributor).Assembly;

        foreach (var resourceName in assembly.GetManifestResourceNames()
                     .Where(x => x.EndsWith(".recipe.json", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)!;
            var recipe = JsonSerializer.Deserialize<RecipeFile>(stream, RecipeJsonOptions);

            if (recipe?.Agent != null)
            {
                recipes.Add((GetStarterFileName(resourceName), recipe.Agent));
            }
        }

        return recipes;
    }

    private sealed class RecipeFile
    {
        public RecipeAgent? Agent { get; set; }
    }

    private sealed class RecipeAgent
    {
        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public RecipeModelConfig ModelConfig { get; set; } = new();

        public List<RecipeMcpServer> McpServers { get; set; } = [];

        public List<RecipePlugin> Plugins { get; set; } = [];

        public List<RecipeAutomation> Automations { get; set; } = [];
    }

    private sealed class RecipeModelConfig
    {
        public string? Type { get; set; }

        public string? Model { get; set; }

        public int MaxInputTokens { get; set; }

        public int MaxOutputTokens { get; set; }

        public string? ChatSystemPrompt { get; set; }

        public double Temperature { get; set; }

        public double TopP { get; set; }

        public double FrequencyPenalty { get; set; }

        public double PresencePenalty { get; set; }

        public string? ImageType { get; set; }

        public string? ImageModel { get; set; }

        public string? VideoType { get; set; }

        public string? VideoModel { get; set; }

        public string? AudioType { get; set; }

        public string? AudioModel { get; set; }

        public string? EmbeddingType { get; set; }

        public string? EmbeddingModel { get; set; }

        public int EmbeddingDimension { get; set; }
    }

    private sealed class RecipeMcpServer
    {
        public string Name { get; set; } = null!;

        public string Endpoint { get; set; } = null!;

        public AgentMcpTransportType TransportType { get; set; }

        public McpToolApprovalMode ApprovalMode { get; set; } = McpToolApprovalMode.Destructive;
    }

    private sealed class RecipePlugin
    {
        public string PluginName { get; set; } = null!;

        public AgentPluginConfigurationDictionary Configuration { get; set; } = new();
    }

    private sealed class RecipeAutomation
    {
        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public AutomationType Type { get; set; } = AutomationType.Manual;

        public AutomationPriority Priority { get; set; } = AutomationPriority.Normal;

        public string? Cron { get; set; }

        public DateTimeExpression? Interval { get; set; }

        public StepExecutionMode StepMode { get; set; }

        public bool ContinueOnStepFailure { get; set; }

        public int MaxRetries { get; set; } = 3;

        public string? TriggerEventName { get; set; }

        public string? WatchPath { get; set; }

        public string? WatchFilter { get; set; }

        public FileWatchChangeTypes WatchChangeTypes { get; set; } = FileWatchChangeTypes.All;

        public bool IncludeSubdirectories { get; set; }

        public List<RecipeAutomationStep> Steps { get; set; } = [];
    }

    private sealed class RecipeAutomationStep
    {
        public int Order { get; set; }

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string? Action { get; set; }

        public List<RecipeAutomationStepParameter> Parameters { get; set; } = [];

        public List<int> Dependencies { get; set; } = [];

        public AutomationStepExecutionType ExecutionType { get; set; } = AutomationStepExecutionType.Direct;

        public string? Condition { get; set; }

        public bool IsConditionAIAssisted { get; set; }
    }

    private sealed class RecipeAutomationStepParameter
    {
        public string? Name { get; set; }

        public string? Value { get; set; }

        public bool IsTemplate { get; set; }
    }
}