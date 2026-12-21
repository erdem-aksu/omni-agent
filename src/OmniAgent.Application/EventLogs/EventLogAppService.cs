using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using OmniAgent.Data;
using OmniAgent.ElasticSearch;
using OmniAgent.ElasticSearch.Models;
using OmniAgent.Extensions;
using OmniAgent.Helpers;
using OmniAgent.Permissions;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Reflection;

namespace OmniAgent.EventLogs;

[Authorize(OmniAgentPermissions.EventLogs)]
[DisableAuditing]
public class EventLogAppService : OmniAgentAppService, IEventLogAppService
{
    private readonly IElastichSearchService _elastichSearchService;
    private readonly IConfiguration _configuration;
    private readonly IRepository<EventLog> _eventLogRepository;

    public EventLogAppService(
        IElastichSearchService elastichSearchService,
        IConfiguration configuration,
        IRepository<EventLog> eventLogRepository)
    {
        _elastichSearchService = elastichSearchService;
        _configuration = configuration;
        _eventLogRepository = eventLogRepository;
    }

    public async Task<GridPagedResultDto<EventLogDto>> GetGridPagedListAsync(GridPagedResultRequestDto input)
    {
        if (_configuration.GetValue<bool>("Logging:Serilog:DatabaseEnabled"))
        {
            var result = await _eventLogRepository.ToPagedResultAsync<EventLog, EventLogDto>(input, AppObjectMapper);

            return result;
        }

        if (_configuration.GetValue<bool>("Logging:Serilog:ElasticSearchEnabled"))
        {
            var skip = Math.Max(input.Skip ?? 0, 0);
            var take = input.Top is >= 10 and <= 100 ? input.Top.Value : 10;

            var response = await _elastichSearchService.SearchAsync<EventLogDocument>(
                sd => sd.From(skip)
                    .Size(take)
                    .Query(
                        q =>
                        {
                            foreach (var filter in input.Filters)
                            {
                                var filterQuery = new QueryDescriptor<EventLogDocument>();

                                if (filter.FilterValue == null)
                                {
                                    continue;
                                }

                                Field field;
                                Type propertyType;

                                try
                                {
                                    var propertyExpression = ExpressionHelper<EventLogDocument>.GetFieldExpression(filter.Property);
                                    propertyType = propertyExpression.ReturnType;
                                    field = _elastichSearchService.Client.Infer.Field(propertyExpression);
                                }
                                catch
                                {
                                    field = new Field(filter.Property);
                                    propertyType = typeof(string);
                                }

                                propertyType = TypeHelper.StripNullable(propertyType);

                                if (propertyType == typeof(string))
                                {
                                    filterQuery.MatchPhrasePrefix(d => d.Field(field).Query(filter.FilterValue));
                                }
                                else if (propertyType == typeof(DateTime))
                                {
                                    var startDateTime = TypeConversionHelper.ChangeType<DateTime>(filter.FilterValue, CultureInfo.CurrentCulture).Date;
                                    var endDateTime = startDateTime.AddDays(1).AddTicks(-1);

                                    filterQuery.Range(r => r.Date(d => d.Field(field).Gte(startDateTime).Lte(endDateTime)));
                                }
                                else if (propertyType.IsEnum)
                                {
                                    var enumValue = (Enum) TypeConversionHelper.ChangeType(filter.FilterValue, propertyType);
                                    filterQuery.Match(d => d.Field(field).Query(enumValue.GetStringValue()));
                                }
                                else
                                {
                                    filterQuery.Term(d => d.Field(field).Value(filter.FilterValue));
                                }

                                q.Bool(
                                    bd =>
                                    {
                                        if (filter.FilterOperator == GridPagedResultRequestDto.GridFilterOperator.NotEquals)
                                        {
                                            bd.MustNot(filterQuery);
                                        }
                                        else
                                        {
                                            bd.Must(filterQuery);
                                        }
                                    }
                                );
                            }
                        }
                    )
                    .Sort(
                        so =>
                        {
                            if (input.Sorts.Count <= 0)
                            {
                                so.Field("@timestamp", d => d.Order(SortOrder.Desc));
                                return;
                            }

                            foreach (var sort in input.Sorts)
                            {
                                Field field;
                                Type propertyType;

                                try
                                {
                                    var propertyExpression = ExpressionHelper<EventLogDocument>.GetFieldExpression(sort.Property);
                                    propertyType = propertyExpression.ReturnType;
                                    field = sort.Property == nameof(EventLogDto.TimeStamp)
                                        ? new Field("@timestamp")
                                        : _elastichSearchService.Client.Infer.Field(propertyExpression);
                                }
                                catch
                                {
                                    field = new Field(sort.Property);
                                    propertyType = typeof(string);
                                }

                                propertyType = TypeHelper.StripNullable(propertyType);

                                if (propertyType == typeof(string))
                                {
                                    field = new Field($"{field}.keyword");
                                }

                                so.Field(
                                    field,
                                    d => d.Order(
                                        sort.SortOrder == GridPagedResultRequestDto.GridSortOrder.Ascending
                                            ? SortOrder.Asc
                                            : SortOrder.Desc
                                    )
                                );
                            }
                        }
                    )
            );

            return new GridPagedResultDto<EventLogDto>
            {
                Data = ObjectMapper.Map<IEnumerable<EventLogDocument>, List<EventLogDto>>(response.Documents),
                Total = (int) response.Total
            };
        }

        return new GridPagedResultDto<EventLogDto>();
    }
}