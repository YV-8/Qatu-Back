using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Services;

public sealed class InvalidSellerRequestException : Exception
{
    public InvalidSellerRequestException(
        IReadOnlyCollection<ValidationErrorDetailDto> details)
        : base("The seller request is invalid.")
    {
        Details = details;
    }

    public string Code => "INVALID_SELLER_REQUEST";
    public IReadOnlyCollection<ValidationErrorDetailDto> Details { get; }
}

public sealed class SellerRequestConflictException : Exception
{
    public SellerRequestConflictException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
