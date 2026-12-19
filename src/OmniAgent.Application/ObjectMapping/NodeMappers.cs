using System;
using System.Linq;
using OmniAgent.Data;
using OmniAgent.Nodes;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class NodeToNodeDtoMapper : MapperBase<Node, NodeDto>
{
    [MapperIgnoreTarget(nameof(NodeDto.Config))]
    public override partial NodeDto Map(Node source);

    [MapperIgnoreTarget(nameof(NodeDto.Config))]
    public override partial void Map(Node source, NodeDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class NodeToNodeListDtoMapper : MapperBase<Node, NodeListDto>
{
    public override partial NodeListDto Map(Node source);

    public override partial void Map(Node source, NodeListDto destination);

    public partial IQueryable<NodeListDto> ProjectTo(IQueryable<Node> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class ServerToNodeUpsertDtoMapper : TwoWayMapperBase<Node, NodeUpsertDto>
{
    [MapperIgnoreTarget(nameof(NodeUpsertDto.Config))]
    [MapperIgnoreTarget(nameof(NodeUpsertDto.RegistryPassword))]
    public override partial NodeUpsertDto Map(Node source);

    [MapperIgnoreTarget(nameof(NodeUpsertDto.Config))]
    [MapperIgnoreTarget(nameof(NodeUpsertDto.RegistryPassword))]
    public override partial void Map(Node source, NodeUpsertDto destination);

    [MapperIgnoreTarget(nameof(Node.Config))]
    [MapperIgnoreTarget(nameof(Node.RegistryPassword))]
    public override partial Node ReverseMap(NodeUpsertDto destination);

    [MapperIgnoreTarget(nameof(Node.Config))]
    [MapperIgnoreTarget(nameof(Node.RegistryPassword))]
    public override partial void ReverseMap(NodeUpsertDto destination, Node source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class NodeToNameValueDtoMapper : MapperBase<Node, NameValueDto<Guid>>
{
    [MapProperty(nameof(Node.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial NameValueDto<Guid> Map(Node source);

    [MapProperty(nameof(Node.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial void Map(Node source, NameValueDto<Guid> destination);

    public partial IQueryable<NameValueDto<Guid>> ProjectTo(IQueryable<Node> source);
}