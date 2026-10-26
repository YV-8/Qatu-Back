using System.Linq.Expressions;

namespace qatu_Backend.Domain.Interfaces;

public interface IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    Task<TEntity?> GetByIdAsync(
        TKey id,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        TKey id,
        CancellationToken cancellationToken = default);

    Task<TEntity> AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default);

    Task Update(TEntity entity);

    Task Remove(TEntity entity);

}