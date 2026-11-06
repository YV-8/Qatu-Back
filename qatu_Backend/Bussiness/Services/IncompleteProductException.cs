using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Services;

public sealed class IncompleteProductException : Exception
{
    public IncompleteProductException(IReadOnlyCollection<ValidationErrorDetailDto> details)
        : base("The product is incomplete and cannot be published.")
    {
        Details = details;
    }

    public string Code => "INCOMPLETE_PRODUCT";
    public IReadOnlyCollection<ValidationErrorDetailDto> Details { get; }
}

public sealed class ProductStatusConflictException : Exception
{
    public ProductStatusConflictException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

public sealed class SellerUnavailableException : Exception
{
    public SellerUnavailableException()
        : base("The seller does not exist or is not approved.")
    {
        Code = "SELLER_UNAVAILABLE";
    }

    public SellerUnavailableException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
