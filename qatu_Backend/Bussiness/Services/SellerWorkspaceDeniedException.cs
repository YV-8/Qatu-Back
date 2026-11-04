namespace qatu_Backend.Bussiness.Services;

public sealed class SellerWorkspaceDeniedException : Exception
{
    public SellerWorkspaceDeniedException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
