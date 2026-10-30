namespace qatu_Backend.Bussiness.Services;

public sealed class ProductFilterException : Exception
{
    public ProductFilterException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
