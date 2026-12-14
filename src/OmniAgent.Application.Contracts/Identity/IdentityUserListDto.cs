using System;
using System.Collections.Generic;

namespace OmniAgent.Identity;

public class IdentityUserListDto : Volo.Abp.Identity.IdentityUserDto
{
    public List<Guid> Roles { get; set; } = [];

    public string? RoleNames { get; set; }
}