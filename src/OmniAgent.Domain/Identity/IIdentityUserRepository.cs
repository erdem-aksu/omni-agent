using System;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

public interface IIdentityUserRepository : Volo.Abp.Identity.IIdentityUserRepository, IRepository<IdentityUser, Guid>;