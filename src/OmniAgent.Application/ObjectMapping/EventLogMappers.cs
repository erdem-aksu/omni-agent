using System;
using System.Linq;
using OmniAgent.ElasticSearch.Models;
using OmniAgent.EventLogs;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EventLogToEventLogDtoMapper : MapperBase<EventLog, EventLogDto>
{
    [MapProperty(new[] { nameof(EventLog.LogEvent), nameof(EventLogDetail.Properties) }, nameof(EventLogDto.Fields))]
    public override partial EventLogDto Map(EventLog source);

    [MapProperty(new[] { nameof(EventLog.LogEvent), nameof(EventLogDetail.Properties) }, nameof(EventLogDto.Fields))]
    public override partial void Map(EventLog source, EventLogDto destination);

    public partial IQueryable<EventLogDto> ProjectTo(IQueryable<EventLog> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EventLogFieldToEventLogFieldDtoMapper : MapperBase<EventLogField, EventLogFieldDto>
{
    public override partial EventLogFieldDto Map(EventLogField source);

    public override partial void Map(EventLogField source, EventLogFieldDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EventLogDocumentToEventLogDtoMapper : MapperBase<EventLogDocument, EventLogDto>
{
    [MapperIgnoreTarget(nameof(EventLogDto.Exception))]
    public override partial EventLogDto Map(EventLogDocument source);

    [MapperIgnoreTarget(nameof(EventLogDto.Exception))]
    public override partial void Map(EventLogDocument source, EventLogDto destination);

    public override void AfterMap(EventLogDocument source, EventLogDto destination)
    {
        destination.Exception = string.Join(Environment.NewLine, source.Exceptions.Select(x => $"{x.Message}{Environment.NewLine}{x.StackTraceString}"));
    }

    public partial IQueryable<EventLogDto> ProjectTo(IQueryable<EventLogDocument> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class EventLogDocumentFieldToEventLogFieldDtoMapper : MapperBase<EventLogDocumentField, EventLogFieldDto>
{
    public override partial EventLogFieldDto Map(EventLogDocumentField source);

    public override partial void Map(EventLogDocumentField source, EventLogFieldDto destination);
}