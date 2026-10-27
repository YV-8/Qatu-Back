namespace qatu_Backend.DataAccess.Repositories;

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Interfaces;

public class Repository<TEntity, TKey> : IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    protected readonly ApplicationDbContext _context;
    protected readonly DbSet<TEntity> _dbSet;

    public Repository(ApplicationDbContext context)
    {
        _context = context;
        _dbSet = context.Set<TEntity>();
    }

    public virtual async Task<TEntity?> GetByIdAsync(
            TKey id,
            CancellationToken cancellationToken = default)
    {
        return await _dbSet.FindAsync(
            new object?[] { id },
            cancellationToken);
    }

    public virtual async Task<bool> ExistsAsync(
        TKey id,
        CancellationToken cancellationToken = default)
    {
        return await GetByIdAsync(id, cancellationToken) is not null;
    }

    public virtual async Task<TEntity> AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default)
    {
        await _dbSet.AddAsync(entity, cancellationToken);
        return entity;
    }

    public virtual Task Update(TEntity entity)
    {
        _dbSet.Update(entity);
        return Task.CompletedTask;
    }

    public virtual Task Remove(TEntity entity)
    {
        _dbSet.Remove(entity);
        return Task.CompletedTask;
    }

}
