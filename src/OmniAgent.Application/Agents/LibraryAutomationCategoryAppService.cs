using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class LibraryAutomationCategoryAppService : OmniAgentAppService, ILibraryAutomationCategoryAppService
{
    private readonly IRepository<LibraryAutomationCategory, Guid> _categoryRepository;

    public LibraryAutomationCategoryAppService(
        IRepository<LibraryAutomationCategory, Guid> categoryRepository)
    {
        _categoryRepository = categoryRepository;
    }

    [Authorize]
    public async Task<List<LibraryAutomationCategoryDto>> GetListAsync(bool includeInactive)
    {
        var query = await _categoryRepository.GetQueryableAsync();

        if (!includeInactive)
        {
            query = query.Where(x => x.IsActive);
        }

        var categories = await AsyncExecuter.ToListAsync(query.OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name));

        return categories.Select(ToDto).ToList();
    }

    private static LibraryAutomationCategoryDto ToDto(LibraryAutomationCategory entity) =>
        new()
        {
            Id = entity.Id,
            Name = entity.Name,
            Slug = entity.Slug,
            Icon = entity.Icon,
            Color = entity.Color,
            DisplayOrder = entity.DisplayOrder,
            IsActive = entity.IsActive
        };
}