using System;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

public interface IIdentityRoleRepository : Volo.Abp.Identity.IIdentityRoleRepository, IRepository<IdentityRole, Guid>;