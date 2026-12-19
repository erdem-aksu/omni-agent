using OmniAgent.Account;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Nodes;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Identity;
using Volo.Abp.Mapperly;

namespace OmniAgent.Blazor.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
[MapExtraProperties]
public partial class IdentityUserDtoToIdentityUserUpdateDtoMapper : MapperBase<IdentityUserDto, IdentityUserUpdateDto>
{
    [MapperIgnoreTarget(nameof(IdentityUserUpdateDto.Password))]
    [MapperIgnoreTarget(nameof(IdentityUserUpdateDto.RoleNames))]
    public override partial IdentityUserUpdateDto Map(IdentityUserDto source);

    [MapperIgnoreTarget(nameof(IdentityUserUpdateDto.Password))]
    [MapperIgnoreTarget(nameof(IdentityUserUpdateDto.RoleNames))]
    public override partial void Map(IdentityUserDto source, IdentityUserUpdateDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
[MapExtraProperties]
public partial class IdentityRoleDtoToIdentityRoleUpdateDtoMapper : MapperBase<IdentityRoleDto, IdentityRoleUpdateDto>
{
    public override partial IdentityRoleUpdateDto Map(IdentityRoleDto source);

    public override partial void Map(IdentityRoleDto source, IdentityRoleUpdateDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class ProfileDtoToUpdateProfileDtoMapper : MapperBase<ProfileDto, UpdateProfileDto>
{
    public override partial UpdateProfileDto Map(ProfileDto source);

    public override partial void Map(ProfileDto source, UpdateProfileDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class NodeDtoToNodeUpsertDtoMapper : MapperBase<NodeDto, NodeUpsertDto>
{
    public override partial NodeUpsertDto Map(NodeDto source);

    public override partial void Map(NodeDto source, NodeUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentDtoToAgentUpsertDtoMapper : MapperBase<AgentDto, AgentUpsertDto>
{
    [MapperIgnoreTarget(nameof(AgentUpsertDto.SkillIds))]
    public override partial AgentUpsertDto Map(AgentDto source);

    [MapperIgnoreTarget(nameof(AgentUpsertDto.SkillIds))]
    public override partial void Map(AgentDto source, AgentUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentModelConfigDtoToAgentModelConfigUpsertDtoMapper : MapperBase<AgentModelConfigDto, AgentModelConfigUpsertDto>
{
    public override partial AgentModelConfigUpsertDto Map(AgentModelConfigDto source);

    public override partial void Map(AgentModelConfigDto source, AgentModelConfigUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentKnowledgeDtoToAgentKnowledgeUpsertDtoMapper : MapperBase<AgentKnowledgeDto, AgentKnowledgeUpsertDto>
{
    public override partial AgentKnowledgeUpsertDto Map(AgentKnowledgeDto source);

    public override partial void Map(AgentKnowledgeDto source, AgentKnowledgeUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentMcpServerDtoToAgentMcpServerUpsertDtoMapper : MapperBase<AgentMcpServerDto, AgentMcpServerUpsertDto>
{
    public override partial AgentMcpServerUpsertDto Map(AgentMcpServerDto source);

    public override partial void Map(AgentMcpServerDto source, AgentMcpServerUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentMcpServerUpsertDtoToAgentMcpServerUpsertDtoMapper : MapperBase<AgentMcpServerUpsertDto, AgentMcpServerUpsertDto>
{
    public override partial AgentMcpServerUpsertDto Map(AgentMcpServerUpsertDto source);

    public override partial void Map(AgentMcpServerUpsertDto source, AgentMcpServerUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentToolPolicyRuleToAgentToolPolicyRuleMapper : MapperBase<AgentToolPolicyRule, AgentToolPolicyRule>
{
    public override partial AgentToolPolicyRule Map(AgentToolPolicyRule source);

    public override partial void Map(AgentToolPolicyRule source, AgentToolPolicyRule destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentPluginDtoToAgentPluginUpsertDtoMapper : MapperBase<AgentPluginDto, AgentPluginUpsertDto>
{
    public override partial AgentPluginUpsertDto Map(AgentPluginDto source);

    public override partial void Map(AgentPluginDto source, AgentPluginUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AutomationDtoToAutomationUpsertDtoMapper : MapperBase<AutomationDto, AutomationUpsertDto>
{
    public override partial AutomationUpsertDto Map(AutomationDto source);

    public override partial void Map(AutomationDto source, AutomationUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AutomationUpsertDtoToAutomationUpsertDtoMapper : MapperBase<AutomationUpsertDto, AutomationUpsertDto>
{
    public override partial AutomationUpsertDto Map(AutomationUpsertDto source);

    public override partial void Map(AutomationUpsertDto source, AutomationUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AutomationStepDtoToAutomationStepUpsertDtoMapper : MapperBase<AutomationStepDto, AutomationStepUpsertDto>
{
    public override partial AutomationStepUpsertDto Map(AutomationStepDto source);

    public override partial void Map(AutomationStepDto source, AutomationStepUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AutomationStepUpsertDtoToAutomationStepUpsertDtoMapper : MapperBase<AutomationStepUpsertDto, AutomationStepUpsertDto>
{
    public override partial AutomationStepUpsertDto Map(AutomationStepUpsertDto source);

    public override partial void Map(AutomationStepUpsertDto source, AutomationStepUpsertDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AutomationStepParameterDtoToAutomationStepParameterDtoMapper : MapperBase<AutomationStepParameterDto, AutomationStepParameterDto>
{
    public override partial AutomationStepParameterDto Map(AutomationStepParameterDto source);

    public override partial void Map(AutomationStepParameterDto source, AutomationStepParameterDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class LibraryAutomationPublicDtoToLibraryAutomationPublishDtoMapper : MapperBase<LibraryAutomationPublicDto, LibraryAutomationPublishDto>
{
    public override partial LibraryAutomationPublishDto Map(LibraryAutomationPublicDto source);

    public override partial void Map(LibraryAutomationPublicDto source, LibraryAutomationPublishDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class LibraryAutomationCreatedDtoToLibraryAutomationPublishDtoMapper : MapperBase<LibraryAutomationCreatedDto, LibraryAutomationPublishDto>
{
    public override partial LibraryAutomationPublishDto Map(LibraryAutomationCreatedDto source);

    public override partial void Map(LibraryAutomationCreatedDto source, LibraryAutomationPublishDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class LibraryAutomationPendingChangeDtoToLibraryAutomationPublishDtoMapper : MapperBase<LibraryAutomationPendingChangeDto, LibraryAutomationPublishDto>
{
    public override partial LibraryAutomationPublishDto Map(LibraryAutomationPendingChangeDto source);

    public override partial void Map(LibraryAutomationPendingChangeDto source, LibraryAutomationPublishDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseDeepCloning = true)]
public partial class AgentPluginConfigurationDictionaryCloneMapper : MapperBase<AgentPluginConfigurationDictionary, AgentPluginConfigurationDictionary>
{
    public override partial AgentPluginConfigurationDictionary Map(AgentPluginConfigurationDictionary source);

    public override partial void Map(AgentPluginConfigurationDictionary source, AgentPluginConfigurationDictionary destination);
}