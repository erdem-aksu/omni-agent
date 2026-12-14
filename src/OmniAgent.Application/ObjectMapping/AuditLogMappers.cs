using System.Linq;
using OmniAgent.AuditLogs;
using Riok.Mapperly.Abstractions;
using Volo.Abp.AuditLogging;
using Volo.Abp.Mapperly;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AuditLogToAuditLogDtoMapper : MapperBase<AuditLog, AuditLogDto>
{
    public override partial AuditLogDto Map(AuditLog source);

    public override partial void Map(AuditLog source, AuditLogDto destination);

    public partial IQueryable<AuditLogDto> ProjectTo(IQueryable<AuditLog> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AuditLogActionToAuditLogActionDtoMapper : MapperBase<AuditLogAction, AuditLogActionDto>
{
    public override partial AuditLogActionDto Map(AuditLogAction source);

    public override partial void Map(AuditLogAction source, AuditLogActionDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EntityChangeToEntityChangeDtoMapper : MapperBase<EntityChange, EntityChangeDto>
{
    public override partial EntityChangeDto Map(EntityChange source);

    public override partial void Map(EntityChange source, EntityChangeDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EntityPropertyChangeToEntityPropertyChangeDtoMapper : MapperBase<EntityPropertyChange, EntityPropertyChangeDto>
{
    public override partial EntityPropertyChangeDto Map(EntityPropertyChange source);

    public override partial void Map(EntityPropertyChange source, EntityPropertyChangeDto destination);
}