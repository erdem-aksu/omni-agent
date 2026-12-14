using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Account;
using OmniAgent.Data;
using OmniAgent.Identity;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Identity;
using Volo.Abp.Mapperly;

namespace OmniAgent.ObjectMapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class IdentityUserToProfileDtoMapper : MapperBase<IdentityUser, ProfileDto>
{
    public override partial ProfileDto Map(IdentityUser source);

    public override partial void Map(IdentityUser source, ProfileDto destination);

    public override void AfterMap(IdentityUser source, ProfileDto destination)
    {
        destination.HasPassword = source.PasswordHash != null;
        destination.DisplayName = source.ExtraProperties.TryGetValue("DisplayName", out var displayName) ? displayName?.ToString() : null;
    }
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class IdentityUserToIdentityUserListDtoMapper : MapperBase<IdentityUser, IdentityUserListDto>
{
    [MapPropertyFromSource(nameof(IdentityUserListDto.Roles), Use = nameof(MapRoles))]
    public override partial IdentityUserListDto Map(IdentityUser source);

    [MapPropertyFromSource(nameof(IdentityUserListDto.Roles), Use = nameof(MapRoles))]
    public override partial void Map(IdentityUser source, IdentityUserListDto destination);

    public partial IQueryable<IdentityUserListDto> ProjectTo(IQueryable<IdentityUser> source);

    private static List<Guid> MapRoles(IdentityUser source) => source.Roles.Select(r => r.RoleId).ToList();
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class IdentityUserToNameValueDtoMapper : MapperBase<IdentityUser, NameValueDto<Guid>>
{
    [MapProperty(nameof(IdentityUser.UserName), nameof(NameValueDto<Guid>.Name))]
    [MapProperty(nameof(IdentityUser.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial NameValueDto<Guid> Map(IdentityUser source);

    [MapProperty(nameof(IdentityUser.UserName), nameof(NameValueDto<Guid>.Name))]
    [MapProperty(nameof(IdentityUser.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial void Map(IdentityUser source, NameValueDto<Guid> destination);

    public partial IQueryable<NameValueDto<Guid>> ProjectTo(IQueryable<IdentityUser> source);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class IdentityRoleToNameValueDtoMapper : MapperBase<IdentityRole, NameValueDto<Guid>>
{
    [MapProperty(nameof(IdentityRole.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial NameValueDto<Guid> Map(IdentityRole source);

    [MapProperty(nameof(IdentityRole.Id), nameof(NameValueDto<Guid>.Value))]
    public override partial void Map(IdentityRole source, NameValueDto<Guid> destination);
}