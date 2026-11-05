using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public static class ProductLifecycle
{
    private static readonly IReadOnlyDictionary<ProductStatus, ProductStatus[]> Allowed =
        new Dictionary<ProductStatus, ProductStatus[]>
        {
            [ProductStatus.Published] = new[] { ProductStatus.Withdrawn, ProductStatus.Archived },
            [ProductStatus.Withdrawn] = new[] { ProductStatus.Published, ProductStatus.Archived },
            [ProductStatus.Archived]  = new[] { ProductStatus.Withdrawn },
        };

    public static bool CanTransition(ProductStatus from, ProductStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static string ToApiName(ProductStatus status) => status.ToString().ToLowerInvariant();
}

public static class ProductStatusParser
{
    public static string AllowedNames { get; } =
        string.Join(", ", Enum.GetNames<ProductStatus>().Select(n => n.ToLowerInvariant()));

    /// Acepta "draft", "published", "withdrawn", "archived" (sin importar mayúsculas). Rechaza números.
    public static bool TryParse(string? value, out ProductStatus status)
    {
        status = default;
        return !string.IsNullOrWhiteSpace(value)
            && value.All(char.IsLetter)
            && Enum.TryParse(value, ignoreCase: true, out status)
            && Enum.IsDefined(status);
    }
}