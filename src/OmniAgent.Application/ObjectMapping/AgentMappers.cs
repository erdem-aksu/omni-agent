using System;
using System.Linq;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using OmniAgent.Nodes;
using Riok.Mapperly.Abstractions;
using Volo.Abp;
using Volo.Abp.Mapperly;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class NameValueToNameValueDtoMapper : TwoWayMapperBase<NameValue, NameValueDto>
{
    public override partial NameValueDto Map(NameValue source);

    public override partial void Map(NameValue source, NameValueDto destination);

    public override partial NameValue ReverseMap(NameValueDto destination);

    public override partial void ReverseMap(NameValueDto destination, NameValue source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentToAgentDtoMapper : MapperBase<Agent, AgentDto>
{
    private readonly AgentModelConfigToAgentModelConfigDtoMapper _modelConfigMapper;
    private readonly AgentPluginToAgentPluginDtoMapper _pluginMapper;

    public AgentToAgentDtoMapper(
        AgentModelConfigToAgentModelConfigDtoMapper modelConfigMapper,
        AgentPluginToAgentPluginDtoMapper pluginMapper)
    {
        _modelConfigMapper = modelConfigMapper;
        _pluginMapper = pluginMapper;
    }

    [MapperIgnoreTarget(nameof(AgentDto.ModelConfig))]
    [MapperIgnoreTarget(nameof(AgentDto.Plugins))]
    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    [MapperIgnoreTarget(nameof(AgentDto.Skills))]
    [MapperIgnoreTarget(nameof(AgentDto.Automations))]
    [MapProperty(nameof(Agent.Node) + "." + nameof(Node.Kind), nameof(AgentDto.NodeKind))]
    public override partial AgentDto Map(Agent source);

    [MapperIgnoreTarget(nameof(AgentDto.ModelConfig))]
    [MapperIgnoreTarget(nameof(AgentDto.Plugins))]
    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    [MapperIgnoreTarget(nameof(AgentDto.Skills))]
    [MapperIgnoreTarget(nameof(AgentDto.Automations))]
    [MapProperty(nameof(Agent.Node) + "." + nameof(Node.Kind), nameof(AgentDto.NodeKind))]
    public override partial void Map(Agent source, AgentDto destination);

    public override void AfterMap(Agent source, AgentDto destination)
    {
        destination.ModelConfig = _modelConfigMapper.Map(source.ModelConfig);
        destination.Plugins = source.Plugins.Select(MapPlugin).ToList();
    }

    private AgentPluginDto MapPlugin(AgentPlugin source)
    {
        var destination = _pluginMapper.Map(source);
        _pluginMapper.AfterMap(source, destination);
        return destination;
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentToAgentListDtoMapper : MapperBase<Agent, AgentListDto>
{
    [MapProperty(nameof(Agent.Plugins) + ".Count", nameof(AgentListDto.PluginsCount))]
    [MapProperty(nameof(Agent.McpServers) + ".Count", nameof(AgentListDto.McpServersCount))]
    [MapperIgnoreTarget(nameof(AgentListDto.AutomationsCount))]
    [MapperIgnoreTarget(nameof(AgentListDto.IsShared))]
    public override partial AgentListDto Map(Agent source);

    [MapProperty(nameof(Agent.Plugins) + ".Count", nameof(AgentListDto.PluginsCount))]
    [MapProperty(nameof(Agent.McpServers) + ".Count", nameof(AgentListDto.McpServersCount))]
    [MapperIgnoreTarget(nameof(AgentListDto.AutomationsCount))]
    [MapperIgnoreTarget(nameof(AgentListDto.IsShared))]
    public override partial void Map(Agent source, AgentListDto destination);

    public partial IQueryable<AgentListDto> ProjectTo(IQueryable<Agent> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentSkillToAgentSkillDtoMapper : MapperBase<AgentSkill, AgentSkillDto>
{
    [MapperIgnoreTarget(nameof(AgentSkillDto.Files))]
    [MapProperty(nameof(AgentSkill.Files) + ".Count", nameof(AgentSkillDto.FileCount))]
    public override partial AgentSkillDto Map(AgentSkill source);

    [MapperIgnoreTarget(nameof(AgentSkillDto.Files))]
    [MapProperty(nameof(AgentSkill.Files) + ".Count", nameof(AgentSkillDto.FileCount))]
    public override partial void Map(AgentSkill source, AgentSkillDto destination);

    public partial IQueryable<AgentSkillDto> ProjectTo(IQueryable<AgentSkill> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentToAgentUpsertDtoMapper : TwoWayMapperBase<Agent, AgentUpsertDto>
{
    private readonly AgentModelConfigToAgentModelConfigUpsertDtoMapper _modelConfigMapper;
    private readonly AgentPluginToAgentPluginUpsertDtoMapper _pluginMapper;

    public AgentToAgentUpsertDtoMapper(
        AgentModelConfigToAgentModelConfigUpsertDtoMapper modelConfigMapper,
        AgentPluginToAgentPluginUpsertDtoMapper pluginMapper)
    {
        _modelConfigMapper = modelConfigMapper;
        _pluginMapper = pluginMapper;
    }

    [MapperIgnoreTarget(nameof(AgentUpsertDto.ModelConfig))]
    [MapperIgnoreTarget(nameof(AgentUpsertDto.Plugins))]
    [MapperIgnoreTarget(nameof(AgentUpsertDto.SkillIds))]
    public override partial AgentUpsertDto Map(Agent source);

    [MapperIgnoreTarget(nameof(AgentUpsertDto.ModelConfig))]
    [MapperIgnoreTarget(nameof(AgentUpsertDto.Plugins))]
    [MapperIgnoreTarget(nameof(AgentUpsertDto.SkillIds))]
    public override partial void Map(Agent source, AgentUpsertDto destination);

    [MapperIgnoreTarget(nameof(Agent.ModelConfig))]
    [MapperIgnoreTarget(nameof(Agent.McpServers))]
    [MapperIgnoreTarget(nameof(Agent.Plugins))]
    [MapperIgnoreTarget(nameof(Agent.SkillAttachments))]
    [MapperIgnoreTarget(nameof(Agent.AllowSkillProposals))]
    public override partial Agent ReverseMap(AgentUpsertDto destination);

    [MapperIgnoreTarget(nameof(Agent.ModelConfig))]
    [MapperIgnoreTarget(nameof(Agent.McpServers))]
    [MapperIgnoreTarget(nameof(Agent.Plugins))]
    [MapperIgnoreTarget(nameof(Agent.SkillAttachments))]
    [MapperIgnoreTarget(nameof(Agent.AllowSkillProposals))]
    public override partial void ReverseMap(AgentUpsertDto destination, Agent source);

    public override void AfterMap(Agent source, AgentUpsertDto destination)
    {
        destination.ModelConfig = _modelConfigMapper.Map(source.ModelConfig);
        destination.Plugins = source.Plugins.Select(MapPlugin).ToList();
    }

    public override void AfterReverseMap(AgentUpsertDto destination, Agent source)
    {
        if (destination.ModelConfig != null)
        {
            _modelConfigMapper.ReverseMap(destination.ModelConfig, source.ModelConfig);
        }
    }

    private AgentPluginUpsertDto MapPlugin(AgentPlugin source)
    {
        var destination = _pluginMapper.Map(source);
        _pluginMapper.AfterMap(source, destination);
        return destination;
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentToNameValueDtoMapper : MapperBase<Agent, NameValueDto<Guid>>
{
    [MapProperty(nameof(Agent.Id), nameof(NameValueDto<Guid>.Value))]
    [MapPropertyFromSource(nameof(NameValueDto<Guid>.Name), Use = nameof(MapName))]
    public override partial NameValueDto<Guid> Map(Agent source);

    [MapProperty(nameof(Agent.Id), nameof(NameValueDto<Guid>.Value))]
    [MapPropertyFromSource(nameof(NameValueDto<Guid>.Name), Use = nameof(MapName))]
    public override partial void Map(Agent source, NameValueDto<Guid> destination);

    public partial IQueryable<NameValueDto<Guid>> ProjectTo(IQueryable<Agent> source);

    private static string? MapName(Agent source) => source.User != null ? source.User.Name + " - " + source.Name : source.Name;
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentResourceLimitsToAgentResourceLimitsDtoMapper : TwoWayMapperBase<AgentResourceLimits, AgentResourceLimitsDto>
{
    public override partial AgentResourceLimitsDto Map(AgentResourceLimits source);

    public override partial void Map(AgentResourceLimits source, AgentResourceLimitsDto destination);

    public override partial AgentResourceLimits ReverseMap(AgentResourceLimitsDto destination);

    public override partial void ReverseMap(AgentResourceLimitsDto destination, AgentResourceLimits source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentLogToAgentLogDtoMapper : MapperBase<AgentLog, AgentLogDto>
{
    public override partial AgentLogDto Map(AgentLog source);

    public override partial void Map(AgentLog source, AgentLogDto destination);

    public partial IQueryable<AgentLogDto> ProjectTo(IQueryable<AgentLog> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentLogToAgentLogUpsertDtoMapper : TwoWayMapperBase<AgentLog, AgentLogUpsertDto>
{
    public override partial AgentLogUpsertDto Map(AgentLog source);

    public override partial void Map(AgentLog source, AgentLogUpsertDto destination);

    public override partial AgentLog ReverseMap(AgentLogUpsertDto destination);

    public override partial void ReverseMap(AgentLogUpsertDto destination, AgentLog source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentLogToAgentLogPublicDtoMapper : MapperBase<AgentLog, AgentLogPublicDto>
{
    public override partial AgentLogPublicDto Map(AgentLog source);

    public override partial void Map(AgentLog source, AgentLogPublicDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentKnowledgeToAgentKnowledgeDtoMapper : MapperBase<AgentKnowledge, AgentKnowledgeDto>
{
    public override partial AgentKnowledgeDto Map(AgentKnowledge source);

    public override partial void Map(AgentKnowledge source, AgentKnowledgeDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentKnowledgeToAgentKnowledgeListDtoMapper : MapperBase<AgentKnowledge, AgentKnowledgeListDto>
{
    public override partial AgentKnowledgeListDto Map(AgentKnowledge source);

    public override partial void Map(AgentKnowledge source, AgentKnowledgeListDto destination);

    public partial IQueryable<AgentKnowledgeListDto> ProjectTo(IQueryable<AgentKnowledge> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentKnowledgeToAgentKnowledgeUpsertDtoMapper : TwoWayMapperBase<AgentKnowledge, AgentKnowledgeUpsertDto>
{
    public override partial AgentKnowledgeUpsertDto Map(AgentKnowledge source);

    public override partial void Map(AgentKnowledge source, AgentKnowledgeUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentKnowledge.Id))]
    [MapperIgnoreTarget(nameof(AgentKnowledge.AgentId))]
    [MapperIgnoreTarget(nameof(AgentKnowledge.Content))]
    public override partial AgentKnowledge ReverseMap(AgentKnowledgeUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentKnowledge.Id))]
    [MapperIgnoreTarget(nameof(AgentKnowledge.AgentId))]
    [MapperIgnoreTarget(nameof(AgentKnowledge.Content))]
    public override partial void ReverseMap(AgentKnowledgeUpsertDto destination, AgentKnowledge source);

    public override void AfterReverseMap(AgentKnowledgeUpsertDto destination, AgentKnowledge source)
    {
        source.AgentId = source.AgentId == Guid.Empty ? destination.AgentId : source.AgentId;
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentModelConfigToAgentModelConfigDtoMapper : MapperBase<AgentModelConfig, AgentModelConfigDto>
{
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.EmbeddingApiSecret))]
    public override partial AgentModelConfigDto Map(AgentModelConfig source);

    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigDto.EmbeddingApiSecret))]
    public override partial void Map(AgentModelConfig source, AgentModelConfigDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentModelConfigToAgentModelConfigUpsertDtoMapper : TwoWayMapperBase<AgentModelConfig, AgentModelConfigUpsertDto>
{
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.EmbeddingApiSecret))]
    public override partial AgentModelConfigUpsertDto Map(AgentModelConfig source);

    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfigUpsertDto.EmbeddingApiSecret))]
    public override partial void Map(AgentModelConfig source, AgentModelConfigUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentModelConfig.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.EmbeddingApiSecret))]
    public override partial AgentModelConfig ReverseMap(AgentModelConfigUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentModelConfig.ApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ImageApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.ImageApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.VideoApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.VideoApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.AudioApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.AudioApiSecret))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.EmbeddingApiKey))]
    [MapperIgnoreTarget(nameof(AgentModelConfig.EmbeddingApiSecret))]
    public override partial void ReverseMap(AgentModelConfigUpsertDto destination, AgentModelConfig source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentMcpServerToAgentMcpServerDtoMapper : MapperBase<AgentMcpServer, AgentMcpServerDto>
{
    public override partial AgentMcpServerDto Map(AgentMcpServer source);

    public override partial void Map(AgentMcpServer source, AgentMcpServerDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentMcpServerToAgentMcpServerUpsertDtoMapper : TwoWayMapperBase<AgentMcpServer, AgentMcpServerUpsertDto>
{
    public override partial AgentMcpServerUpsertDto Map(AgentMcpServer source);

    public override partial void Map(AgentMcpServer source, AgentMcpServerUpsertDto destination);

    public override partial AgentMcpServer ReverseMap(AgentMcpServerUpsertDto destination);

    public override partial void ReverseMap(AgentMcpServerUpsertDto destination, AgentMcpServer source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentPluginToAgentPluginDtoMapper : MapperBase<AgentPlugin, AgentPluginDto>
{
    private readonly AgentPluginManager _agentPluginManager;

    public AgentPluginToAgentPluginDtoMapper(AgentPluginManager agentPluginManager)
    {
        _agentPluginManager = agentPluginManager;
    }

    [MapperIgnoreTarget(nameof(AgentPluginDto.Configuration))]
    public override partial AgentPluginDto Map(AgentPlugin source);

    [MapperIgnoreTarget(nameof(AgentPluginDto.Configuration))]
    public override partial void Map(AgentPlugin source, AgentPluginDto destination);

    public override void AfterMap(AgentPlugin source, AgentPluginDto destination)
    {
        destination.Configuration = MapConfiguration(source, destination.Configuration);
    }

    private AgentPluginConfigurationDictionary MapConfiguration(AgentPlugin source, AgentPluginConfigurationDictionary? destinationConfiguration)
    {
        var plugin = _agentPluginManager.GetPluginDefinition(source.PluginName);
        return plugin == null
            ? source.Configuration
            : _agentPluginManager.MapConfiguration(source.Configuration, destinationConfiguration ?? new AgentPluginConfigurationDictionary(), plugin.FieldDefinitions);
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentPluginToAgentPluginUpsertDtoMapper : TwoWayMapperBase<AgentPlugin, AgentPluginUpsertDto>
{
    private readonly AgentPluginManager _agentPluginManager;

    public AgentPluginToAgentPluginUpsertDtoMapper(AgentPluginManager agentPluginManager)
    {
        _agentPluginManager = agentPluginManager;
    }

    [MapperIgnoreTarget(nameof(AgentPluginUpsertDto.Configuration))]
    public override partial AgentPluginUpsertDto Map(AgentPlugin source);

    [MapperIgnoreTarget(nameof(AgentPluginUpsertDto.Configuration))]
    public override partial void Map(AgentPlugin source, AgentPluginUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentPlugin.Configuration))]
    public override partial AgentPlugin ReverseMap(AgentPluginUpsertDto destination);

    [MapperIgnoreTarget(nameof(AgentPlugin.Configuration))]
    public override partial void ReverseMap(AgentPluginUpsertDto destination, AgentPlugin source);

    public override void AfterMap(AgentPlugin source, AgentPluginUpsertDto destination)
    {
        destination.Configuration = MapConfiguration(source, destination.Configuration);
    }

    private AgentPluginConfigurationDictionary MapConfiguration(AgentPlugin source, AgentPluginConfigurationDictionary? destinationConfiguration)
    {
        var plugin = _agentPluginManager.GetPluginDefinition(source.PluginName);
        return plugin == null
            ? source.Configuration
            : _agentPluginManager.MapConfiguration(source.Configuration, destinationConfiguration ?? new AgentPluginConfigurationDictionary(), plugin.FieldDefinitions);
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationToAutomationDtoMapper : MapperBase<Automation, AutomationDto>
{
    [MapperIgnoreTarget(nameof(AutomationDto.TimeZone))]
    public override partial AutomationDto Map(Automation source);

    [MapperIgnoreTarget(nameof(AutomationDto.TimeZone))]
    public override partial void Map(Automation source, AutomationDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationToAutomationUpsertDtoMapper : TwoWayMapperBase<Automation, AutomationUpsertDto>
{
    public override partial AutomationUpsertDto Map(Automation source);

    public override partial void Map(Automation source, AutomationUpsertDto destination);

    [MapperIgnoreTarget(nameof(Automation.Status))]
    [MapperIgnoreTarget(nameof(Automation.LastExecution))]
    [MapperIgnoreTarget(nameof(Automation.NextExecution))]
    public override partial Automation ReverseMap(AutomationUpsertDto destination);

    [MapperIgnoreTarget(nameof(Automation.Status))]
    [MapperIgnoreTarget(nameof(Automation.LastExecution))]
    [MapperIgnoreTarget(nameof(Automation.NextExecution))]
    public override partial void ReverseMap(AutomationUpsertDto destination, Automation source);

    public override void AfterReverseMap(AutomationUpsertDto destination, Automation source)
    {
        source.Status = source.Id != Guid.Empty
            ? source.Status
            : destination.Type is AutomationType.Scheduled or AutomationType.Manual
                ? AutomationStatus.Pending
                : AutomationStatus.InProgress;
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationStepToAutomationStepDtoMapper : MapperBase<AutomationStep, AutomationStepDto>
{
    public override partial AutomationStepDto Map(AutomationStep source);

    public override partial void Map(AutomationStep source, AutomationStepDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationStepToAutomationStepUpsertDtoMapper : TwoWayMapperBase<AutomationStep, AutomationStepUpsertDto>
{
    public override partial AutomationStepUpsertDto Map(AutomationStep source);

    public override partial void Map(AutomationStep source, AutomationStepUpsertDto destination);

    public override partial AutomationStep ReverseMap(AutomationStepUpsertDto destination);

    public override partial void ReverseMap(AutomationStepUpsertDto destination, AutomationStep source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationStepParameterToAutomationStepParameterDtoMapper : TwoWayMapperBase<AutomationStepParameter, AutomationStepParameterDto>
{
    public override partial AutomationStepParameterDto Map(AutomationStepParameter source);

    public override partial void Map(AutomationStepParameter source, AutomationStepParameterDto destination);

    public override partial AutomationStepParameter ReverseMap(AutomationStepParameterDto destination);

    public override partial void ReverseMap(AutomationStepParameterDto destination, AutomationStepParameter source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, AllowNullPropertyAssignment = false)]
public partial class AutomationToAutomationUpdateForClientDtoMapper : TwoWayMapperBase<Automation, AutomationUpdateForClientDto>
{
    public override partial AutomationUpdateForClientDto Map(Automation source);

    public override partial void Map(Automation source, AutomationUpdateForClientDto destination);

    public override partial Automation ReverseMap(AutomationUpdateForClientDto destination);

    public override partial void ReverseMap(AutomationUpdateForClientDto destination, Automation source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationStepToAutomationStepUpdateForClientDtoMapper : TwoWayMapperBase<AutomationStep, AutomationStepUpdateForClientDto>
{
    public override partial AutomationStepUpdateForClientDto Map(AutomationStep source);

    public override partial void Map(AutomationStep source, AutomationStepUpdateForClientDto destination);

    [MapperIgnoreTarget(nameof(AutomationStep.TargetAgentId))]
    public override partial AutomationStep ReverseMap(AutomationStepUpdateForClientDto destination);

    [MapperIgnoreTarget(nameof(AutomationStep.TargetAgentId))]
    public override partial void ReverseMap(AutomationStepUpdateForClientDto destination, AutomationStep source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentRunToAgentRunDtoMapper : TwoWayMapperBase<AgentRun, AgentRunDto>
{
    [MapperIgnoreTarget(nameof(AgentRunDto.CanResume))]
    public override partial AgentRunDto Map(AgentRun source);

    [MapperIgnoreTarget(nameof(AgentRunDto.CanResume))]
    public override partial void Map(AgentRun source, AgentRunDto destination);

    [MapperIgnoreTarget(nameof(AgentRun.AgentId))]
    [MapperIgnoreTarget(nameof(AgentRun.LastHeartbeatAtUtc))]
    public override partial AgentRun ReverseMap(AgentRunDto destination);

    [MapperIgnoreTarget(nameof(AgentRun.AgentId))]
    [MapperIgnoreTarget(nameof(AgentRun.LastHeartbeatAtUtc))]
    public override partial void ReverseMap(AgentRunDto destination, AgentRun source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentAvailableFunctionsRequestDtoToAgentDtoMapper : MapperBase<AgentAvailableFunctionsRequestDto, AgentDto>
{
    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    public override partial AgentDto Map(AgentAvailableFunctionsRequestDto source);

    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    public override partial void Map(AgentAvailableFunctionsRequestDto source, AgentDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AutomationGenerateStepsDtoToAgentDtoMapper : MapperBase<AutomationGenerateStepsDto, AgentDto>
{
    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    public override partial AgentDto Map(AutomationGenerateStepsDto source);

    [MapperIgnoreTarget(nameof(AgentDto.DisabledPlugins))]
    public override partial void Map(AutomationGenerateStepsDto source, AgentDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentModelConfigUpsertDtoToAgentModelConfigDtoMapper : MapperBase<AgentModelConfigUpsertDto, AgentModelConfigDto>
{
    public override partial AgentModelConfigDto Map(AgentModelConfigUpsertDto source);

    public override partial void Map(AgentModelConfigUpsertDto source, AgentModelConfigDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentMcpServerUpsertDtoToAgentMcpServerDtoMapper : MapperBase<AgentMcpServerUpsertDto, AgentMcpServerDto>
{
    public override partial AgentMcpServerDto Map(AgentMcpServerUpsertDto source);

    public override partial void Map(AgentMcpServerUpsertDto source, AgentMcpServerDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AgentPluginUpsertDtoToAgentPluginDtoMapper : MapperBase<AgentPluginUpsertDto, AgentPluginDto>
{
    public override partial AgentPluginDto Map(AgentPluginUpsertDto source);

    public override partial void Map(AgentPluginUpsertDto source, AgentPluginDto destination);
}