using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public static class ProductSortParser
{
    public static bool TryParse(string? value, out ProductSort sort)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case null:
            case "":
            case "newest":
                sort = ProductSort.Newest;
                return true;
            case "price_asc":
                sort = ProductSort.PriceAsc;
                return true;
            case "price_desc":
                sort = ProductSort.PriceDesc;
                return true;
            case "rating":
                sort = ProductSort.RatingDesc;
                return true;
            default:
                sort = ProductSort.Newest;
                return false;
        }
    }
}