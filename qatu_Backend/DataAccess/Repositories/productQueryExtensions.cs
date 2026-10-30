using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.DataAccess.Repositories;

public static class ProductQueryExtensions
{
    /// <summary>
    /// Orders products for the catalog. Always ends with ProductId so the
    /// order is stable across pages.
    /// </summary>
    public static IOrderedQueryable<Product> ApplySort(
        this IQueryable<Product> query,
        ProductSort sort) => sort switch
    {
        ProductSort.PriceAsc => query
            .OrderBy(product => product.Price)
            .ThenBy(product => product.ProductId),

        ProductSort.PriceDesc => query
            .OrderByDescending(product => product.Price)
            .ThenBy(product => product.ProductId),

        // Average rating (products without ratings count as 0), then number of
        // ratings, so 5.0 with 40 votes goes before 5.0 with 1 vote.
        ProductSort.RatingDesc => query
            .OrderByDescending(product =>
                product.Ratings.Select(rating => (double?)rating.Rating).Average() ?? 0)
            .ThenByDescending(product => product.Ratings.Count)
            .ThenBy(product => product.ProductId),

        ProductSort.NameAsc => query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.ProductId),

        ProductSort.NameDesc => query
            .OrderByDescending(product => product.Name)
            .ThenBy(product => product.ProductId),

        _ => query
            .OrderByDescending(product => product.CreatedAt)
            .ThenBy(product => product.ProductId)
    };
}