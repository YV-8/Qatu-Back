using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public static class ProductSortParser
{
    /// <summary>
    /// Parses the "sort" query value. A missing or blank value means Newest.
    /// Returns false when the value is not supported.
    /// </summary>
    public static bool TryParse(string? value, out ProductSort sort)
    {
        var parsed = true;

        sort = (value?.Trim().ToLowerInvariant()) switch
        {
            null or "" or "newest" => ProductSort.Newest,
            "price_asc" => ProductSort.PriceAsc,
            "price_desc" => ProductSort.PriceDesc,
            "rating_desc" => ProductSort.RatingDesc,
            "name_asc" => ProductSort.NameAsc,
            "name_desc" => ProductSort.NameDesc,
            _ => Unsupported(out parsed)
        };

        return parsed;
    }

    private static ProductSort Unsupported(out bool parsed)
    {
        parsed = false;
        return ProductSort.Newest;
    }
}