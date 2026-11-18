using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces;

public interface ICategoryRepository : IRepository<Category, int>
{
    Task<IReadOnlyCollection<Category>> GetAllOrderedAsync(
        CancellationToken cancellationToken = default
    );
    Task<Category> CreateAsync(
        Category category,
        CancellationToken cancellationToken = default);

    Task<Category?> GetByNameAsync(
        string name,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}