using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents.Seeding;

public class LibraryAutomationCategorySeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IRepository<LibraryAutomationCategory, Guid> _categoryRepository;
    private readonly ILogger<LibraryAutomationCategorySeedContributor> _logger;

    public LibraryAutomationCategorySeedContributor(
        IRepository<LibraryAutomationCategory, Guid> categoryRepository,
        ILogger<LibraryAutomationCategorySeedContributor> logger)
    {
        _categoryRepository = categoryRepository;
        _logger = logger;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        try
        {
            var existingBySlug = (await _categoryRepository.GetListAsync())
                .ToDictionary(x => x.Slug, StringComparer.OrdinalIgnoreCase);

            foreach (var item in LibraryAutomationCategoryDefaults.Items)
            {
                if (!existingBySlug.TryGetValue(item.Slug, out var existing))
                {
                    await _categoryRepository.InsertAsync(LibraryAutomationCategoryDefaults.Create(item), autoSave: true);
                    continue;
                }

                if (existing.Name != item.Name
                    || existing.Icon != item.Icon
                    || existing.Color != item.Color
                    || existing.DisplayOrder != item.DisplayOrder
                    || !existing.IsActive)
                {
                    existing.Name = item.Name;
                    existing.Icon = item.Icon;
                    existing.Color = item.Color;
                    existing.DisplayOrder = item.DisplayOrder;
                    existing.IsActive = true;
                    await _categoryRepository.UpdateAsync(existing);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed library automation categories");
        }
    }
}