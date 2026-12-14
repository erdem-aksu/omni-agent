using System;
using System.Linq;
using OmniAgent.Agents;
using OmniAgent.BlobStoring;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;
using Volo.Abp.ObjectExtending;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationDtoMapper : TwoWayMapperBase<LibraryAutomation, LibraryAutomationDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationToLibraryAutomationDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapperIgnoreTarget(nameof(LibraryAutomationDto.ThumbnailPath))]
    [MapPropertyFromSource(nameof(LibraryAutomationDto.CategoryName), Use = nameof(MapCategoryName))]
    public override partial LibraryAutomationDto Map(LibraryAutomation source);

    [MapperIgnoreTarget(nameof(LibraryAutomationDto.ThumbnailPath))]
    [MapPropertyFromSource(nameof(LibraryAutomationDto.CategoryName), Use = nameof(MapCategoryName))]
    public override partial void Map(LibraryAutomation source, LibraryAutomationDto destination);

    [MapperIgnoreTarget(nameof(LibraryAutomation.User))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.PendingChange))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial LibraryAutomation ReverseMap(LibraryAutomationDto destination);

    [MapperIgnoreTarget(nameof(LibraryAutomation.User))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.PendingChange))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial void ReverseMap(LibraryAutomationDto destination, LibraryAutomation source);

    public override void AfterMap(LibraryAutomation source, LibraryAutomationDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(source.ThumbnailPath);
    }

    public override void AfterReverseMap(LibraryAutomationDto destination, LibraryAutomation source)
    {
        source.ThumbnailPath = _fileUrlProvider.RemoveFileUrl(destination.ThumbnailPath);
    }

    private static string? MapCategoryName(LibraryAutomation source) => source.Category?.Name;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationPendingChangeToLibraryAutomationPendingChangeDtoMapper : MapperBase<LibraryAutomationPendingChange, LibraryAutomationPendingChangeDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationPendingChangeToLibraryAutomationPendingChangeDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChangeDto.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChangeDto.CategoryName))]
    public override partial LibraryAutomationPendingChangeDto Map(LibraryAutomationPendingChange source);

    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChangeDto.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChangeDto.CategoryName))]
    public override partial void Map(LibraryAutomationPendingChange source, LibraryAutomationPendingChangeDto destination);

    public override void AfterMap(LibraryAutomationPendingChange source, LibraryAutomationPendingChangeDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(source.ThumbnailPath);
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationPendingChangeMapper : TwoWayMapperBase<LibraryAutomation, LibraryAutomationPendingChange>
{
    public override partial LibraryAutomationPendingChange Map(LibraryAutomation source);

    public override partial void Map(LibraryAutomation source, LibraryAutomationPendingChange destination);

    [MapperIgnoreTarget(nameof(LibraryAutomation.Id))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ConcurrencyStamp))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.CreationTime))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.CreatorId))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial LibraryAutomation ReverseMap(LibraryAutomationPendingChange destination);

    [MapperIgnoreTarget(nameof(LibraryAutomation.Id))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ConcurrencyStamp))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.CreationTime))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.CreatorId))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial void ReverseMap(LibraryAutomationPendingChange destination, LibraryAutomation source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationListDtoMapper : MapperBase<LibraryAutomation, LibraryAutomationListDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationToLibraryAutomationListDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapPropertyFromSource(nameof(LibraryAutomationListDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationListDto.CategoryName), Use = nameof(MapCategoryName))]
    public override partial LibraryAutomationListDto Map(LibraryAutomation source);

    [MapPropertyFromSource(nameof(LibraryAutomationListDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationListDto.CategoryName), Use = nameof(MapCategoryName))]
    public override partial void Map(LibraryAutomation source, LibraryAutomationListDto destination);

    public override void AfterMap(LibraryAutomation source, LibraryAutomationListDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(destination.ThumbnailPath);
    }

    public partial IQueryable<LibraryAutomationListDto> ProjectTo(IQueryable<LibraryAutomation> source);

    private static string? MapUserName(LibraryAutomation source) => source.User?.Name;

    private static string? MapCategoryName(LibraryAutomation source) => source.Category?.Name;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationPublicListDtoMapper : MapperBase<LibraryAutomation, LibraryAutomationPublicListDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationToLibraryAutomationPublicListDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryName), Use = nameof(MapCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryIcon), Use = nameof(MapCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryColor), Use = nameof(MapCategoryColor))]
    public override partial LibraryAutomationPublicListDto Map(LibraryAutomation source);

    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryName), Use = nameof(MapCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryIcon), Use = nameof(MapCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicListDto.CategoryColor), Use = nameof(MapCategoryColor))]
    public override partial void Map(LibraryAutomation source, LibraryAutomationPublicListDto destination);

    public override void AfterMap(LibraryAutomation source, LibraryAutomationPublicListDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(destination.ThumbnailPath);
    }

    public partial IQueryable<LibraryAutomationPublicListDto> ProjectTo(IQueryable<LibraryAutomation> source);

    private static string? MapUserName(LibraryAutomation source) => source.User == null ? null : source.User.ExtraProperties.TryGetValue("DisplayName", out var displayName) ? displayName?.ToString() ?? source.User.Name : source.User.Name;

    private static string? MapCategoryName(LibraryAutomation source) => source.Category?.Name;

    private static string? MapCategoryIcon(LibraryAutomation source) => source.Category?.Icon;

    private static string? MapCategoryColor(LibraryAutomation source) => source.Category?.Color;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationPublicDtoMapper : MapperBase<LibraryAutomation, LibraryAutomationPublicDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationToLibraryAutomationPublicDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryName), Use = nameof(MapCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryIcon), Use = nameof(MapCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryColor), Use = nameof(MapCategoryColor))]
    public override partial LibraryAutomationPublicDto Map(LibraryAutomation source);

    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.UserName), Use = nameof(MapUserName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryName), Use = nameof(MapCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryIcon), Use = nameof(MapCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationPublicDto.CategoryColor), Use = nameof(MapCategoryColor))]
    public override partial void Map(LibraryAutomation source, LibraryAutomationPublicDto destination);

    public override void AfterMap(LibraryAutomation source, LibraryAutomationPublicDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(destination.ThumbnailPath);
    }

    private static string? MapUserName(LibraryAutomation source) => source.User == null ? null : source.User.ExtraProperties.TryGetValue("DisplayName", out var displayName) ? displayName?.ToString() ?? source.User.Name : source.User.Name;

    private static string? MapCategoryName(LibraryAutomation source) => source.Category?.Name;

    private static string? MapCategoryIcon(LibraryAutomation source) => source.Category?.Icon;

    private static string? MapCategoryColor(LibraryAutomation source) => source.Category?.Color;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationToLibraryAutomationCreatedDtoMapper : MapperBase<LibraryAutomation, LibraryAutomationCreatedDto>
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public LibraryAutomationToLibraryAutomationCreatedDtoMapper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.HasPendingChange), Use = nameof(MapHasPendingChange))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.Name), Use = nameof(MapCreatedName))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.Description), Use = nameof(MapCreatedDescription))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.LongDescription), Use = nameof(MapCreatedLongDescription))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryId), Use = nameof(MapCreatedCategoryId))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryName), Use = nameof(MapCreatedCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryIcon), Use = nameof(MapCreatedCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryColor), Use = nameof(MapCreatedCategoryColor))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.ThumbnailPath), Use = nameof(MapCreatedThumbnailPath))]
    public override partial LibraryAutomationCreatedDto Map(LibraryAutomation source);

    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.HasPendingChange), Use = nameof(MapHasPendingChange))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.Name), Use = nameof(MapCreatedName))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.Description), Use = nameof(MapCreatedDescription))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.LongDescription), Use = nameof(MapCreatedLongDescription))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryId), Use = nameof(MapCreatedCategoryId))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryName), Use = nameof(MapCreatedCategoryName))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryIcon), Use = nameof(MapCreatedCategoryIcon))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.CategoryColor), Use = nameof(MapCreatedCategoryColor))]
    [MapPropertyFromSource(nameof(LibraryAutomationCreatedDto.ThumbnailPath), Use = nameof(MapCreatedThumbnailPath))]
    public override partial void Map(LibraryAutomation source, LibraryAutomationCreatedDto destination);

    public override void AfterMap(LibraryAutomation source, LibraryAutomationCreatedDto destination)
    {
        destination.ThumbnailPath = _fileUrlProvider.GetFileUrl(destination.ThumbnailPath);
    }

    public partial IQueryable<LibraryAutomationCreatedDto> ProjectTo(IQueryable<LibraryAutomation> source);

    private static bool MapHasPendingChange(LibraryAutomation source) => source.PendingChange != null;

    private static string MapCreatedName(LibraryAutomation source) => source.PendingChange?.Name ?? source.Name;

    private static string? MapCreatedDescription(LibraryAutomation source) => source.PendingChange?.Description ?? source.Description;

    private static string? MapCreatedLongDescription(LibraryAutomation source) => source.PendingChange?.LongDescription ?? source.LongDescription;

    private static Guid? MapCreatedCategoryId(LibraryAutomation source) => source.PendingChange?.CategoryId ?? source.CategoryId;

    private static string? MapCreatedCategoryName(LibraryAutomation source) => source.Category?.Name;

    private static string? MapCreatedCategoryIcon(LibraryAutomation source) => source.Category?.Icon;

    private static string? MapCreatedCategoryColor(LibraryAutomation source) => source.Category?.Color;

    private static string? MapCreatedThumbnailPath(LibraryAutomation source) => source.PendingChange?.ThumbnailPath ?? source.ThumbnailPath;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationPublishDtoToLibraryAutomationMapper : TwoWayMapperBase<LibraryAutomationPublishDto, LibraryAutomation>
{
    [MapperIgnoreTarget(nameof(LibraryAutomation.UserId))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Status))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.DisplayOrder))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.UsageCount))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.IsVerified))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.IsFeatured))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial LibraryAutomation Map(LibraryAutomationPublishDto source);

    [MapperIgnoreTarget(nameof(LibraryAutomation.UserId))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Status))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.DisplayOrder))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.UsageCount))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.IsVerified))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.IsFeatured))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.ThumbnailPath))]
    [MapperIgnoreTarget(nameof(LibraryAutomation.Category))]
    public override partial void Map(LibraryAutomationPublishDto source, LibraryAutomation destination);

    public override partial LibraryAutomationPublishDto ReverseMap(LibraryAutomation destination);

    public override partial void ReverseMap(LibraryAutomation destination, LibraryAutomationPublishDto source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationPublishDtoToLibraryAutomationPendingChangeMapper : MapperBase<LibraryAutomationPublishDto, LibraryAutomationPendingChange>
{
    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChange.ThumbnailPath))]
    public override partial LibraryAutomationPendingChange Map(LibraryAutomationPublishDto source);

    [MapperIgnoreTarget(nameof(LibraryAutomationPendingChange.ThumbnailPath))]
    public override partial void Map(LibraryAutomationPublishDto source, LibraryAutomationPendingChange destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationMcpServerToLibraryAutomationMcpServerDtoMapper : TwoWayMapperBase<LibraryAutomationMcpServer, LibraryAutomationMcpServerDto>
{
    public override partial LibraryAutomationMcpServerDto Map(LibraryAutomationMcpServer source);

    public override partial void Map(LibraryAutomationMcpServer source, LibraryAutomationMcpServerDto destination);

    public override partial LibraryAutomationMcpServer ReverseMap(LibraryAutomationMcpServerDto destination);

    public override partial void ReverseMap(LibraryAutomationMcpServerDto destination, LibraryAutomationMcpServer source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationEntryToLibraryAutomationEntryDtoMapper : TwoWayMapperBase<LibraryAutomationEntry, LibraryAutomationEntryDto>
{
    public override partial LibraryAutomationEntryDto Map(LibraryAutomationEntry source);

    public override partial void Map(LibraryAutomationEntry source, LibraryAutomationEntryDto destination);

    public override partial LibraryAutomationEntry ReverseMap(LibraryAutomationEntryDto destination);

    public override partial void ReverseMap(LibraryAutomationEntryDto destination, LibraryAutomationEntry source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationEntryStepToLibraryAutomationEntryStepDtoMapper : TwoWayMapperBase<LibraryAutomationEntryStep, LibraryAutomationEntryStepDto>
{
    public override partial LibraryAutomationEntryStepDto Map(LibraryAutomationEntryStep source);

    public override partial void Map(LibraryAutomationEntryStep source, LibraryAutomationEntryStepDto destination);

    public override partial LibraryAutomationEntryStep ReverseMap(LibraryAutomationEntryStepDto destination);

    public override partial void ReverseMap(LibraryAutomationEntryStepDto destination, LibraryAutomationEntryStep source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationPluginToLibraryAutomationPluginDtoMapper : TwoWayMapperBase<LibraryAutomationPlugin, LibraryAutomationPluginDto>
{
    public override partial LibraryAutomationPluginDto Map(LibraryAutomationPlugin source);

    public override partial void Map(LibraryAutomationPlugin source, LibraryAutomationPluginDto destination);

    public override partial LibraryAutomationPlugin ReverseMap(LibraryAutomationPluginDto destination);

    public override partial void ReverseMap(LibraryAutomationPluginDto destination, LibraryAutomationPlugin source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
[MapExtraProperties(DefinitionChecks = MappingPropertyDefinitionChecks.None)]
public partial class LibraryAutomationModelConfigToLibraryAutomationModelConfigDtoMapper : TwoWayMapperBase<LibraryAutomationModelConfig, LibraryAutomationModelConfigDto>
{
    public override partial LibraryAutomationModelConfigDto Map(LibraryAutomationModelConfig source);

    public override partial void Map(LibraryAutomationModelConfig source, LibraryAutomationModelConfigDto destination);

    public override partial LibraryAutomationModelConfig ReverseMap(LibraryAutomationModelConfigDto destination);

    public override partial void ReverseMap(LibraryAutomationModelConfigDto destination, LibraryAutomationModelConfig source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationMcpServerToAgentMcpServerMapper : TwoWayMapperBase<LibraryAutomationMcpServer, AgentMcpServer>
{
    [MapperIgnoreTarget(nameof(AgentMcpServer.IsActive))]
    public override partial AgentMcpServer Map(LibraryAutomationMcpServer source);

    [MapperIgnoreTarget(nameof(AgentMcpServer.IsActive))]
    public override partial void Map(LibraryAutomationMcpServer source, AgentMcpServer destination);

    public override partial LibraryAutomationMcpServer ReverseMap(AgentMcpServer destination);

    public override partial void ReverseMap(AgentMcpServer destination, LibraryAutomationMcpServer source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationPluginToAgentPluginMapper : TwoWayMapperBase<LibraryAutomationPlugin, AgentPlugin>
{
    [MapperIgnoreTarget(nameof(AgentPlugin.IsEnabled))]
    public override partial AgentPlugin Map(LibraryAutomationPlugin source);

    [MapperIgnoreTarget(nameof(AgentPlugin.IsEnabled))]
    public override partial void Map(LibraryAutomationPlugin source, AgentPlugin destination);

    [MapperIgnoreTarget(nameof(LibraryAutomationPlugin.Configuration))]
    public override partial LibraryAutomationPlugin ReverseMap(AgentPlugin destination);

    [MapperIgnoreTarget(nameof(LibraryAutomationPlugin.Configuration))]
    public override partial void ReverseMap(AgentPlugin destination, LibraryAutomationPlugin source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
[MapExtraProperties(DefinitionChecks = MappingPropertyDefinitionChecks.None)]
public partial class LibraryAutomationModelConfigToAgentModelConfigMapper : TwoWayMapperBase<LibraryAutomationModelConfig, AgentModelConfig>
{
    public override partial AgentModelConfig Map(LibraryAutomationModelConfig source);

    public override partial void Map(LibraryAutomationModelConfig source, AgentModelConfig destination);

    public override partial LibraryAutomationModelConfig ReverseMap(AgentModelConfig destination);

    public override partial void ReverseMap(AgentModelConfig destination, LibraryAutomationModelConfig source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationEntryToAutomationMapper : TwoWayMapperBase<LibraryAutomationEntry, Automation>
{
    [MapperIgnoreTarget(nameof(Automation.IsActive))]
    public override partial Automation Map(LibraryAutomationEntry source);

    [MapperIgnoreTarget(nameof(Automation.IsActive))]
    public override partial void Map(LibraryAutomationEntry source, Automation destination);

    public override partial LibraryAutomationEntry ReverseMap(Automation destination);

    public override partial void ReverseMap(Automation destination, LibraryAutomationEntry source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LibraryAutomationEntryStepToAutomationStepMapper : TwoWayMapperBase<LibraryAutomationEntryStep, AutomationStep>
{
    public override partial AutomationStep Map(LibraryAutomationEntryStep source);

    public override partial void Map(LibraryAutomationEntryStep source, AutomationStep destination);

    public override partial LibraryAutomationEntryStep ReverseMap(AutomationStep destination);

    public override partial void ReverseMap(AutomationStep destination, LibraryAutomationEntryStep source);
}