using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.DataAccess.Repositories;

public sealed class CategoryRepository : Repository<Category, int>, ICategoryRepository
{
    public CategoryRepository(ApplicationDbContext context)
        : base(context)
    {
    }

    public async Task<IReadOnlyCollection<Category>> GetAllOrderedAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Category> CreateAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        _context.Categories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);

        return category;
    }

    public Task<Category?> GetByNameAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        return _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                category => category.Name == name,
                cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }
}
