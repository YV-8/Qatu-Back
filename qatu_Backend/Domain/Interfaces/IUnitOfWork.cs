namespace qatu_Backend.Domain.Interfaces;

public interface IUnitOfWork
{
    ICategoryRepository Categories { get; }
    ISellerProfileRepository SellerProfiles { get; }
    IProductRepository Products { get; }
    IProductRatingRepository ProductRatings { get; }
    IUserRepository Users { get; }

    Task<int> SaveChangesAsync();
    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollbackTransactionAsync();
}
