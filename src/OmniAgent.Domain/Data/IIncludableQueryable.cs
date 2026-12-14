using System.Linq;

namespace OmniAgent.Data;

public interface IIncludableQueryable<out TEntity, out TProperty> : IQueryable<TEntity>;