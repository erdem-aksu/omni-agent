using System;
using System.Collections.Generic;
using OmniAgent.Data;

namespace OmniAgent.Identity;

public class IdentityUserGridPagedResultRequestDto : GridPagedResultRequestDto
{
    public List<Guid>? Roles { get; set; }

    public bool? EmailConfirmed { get; set; }

}