namespace qatu_Backend.Bussiness.Dtos;

public sealed record AuthErrorEnvelope(AuthErrorBody Error);

public sealed record AuthErrorBody(string Code, string Message, string RequestId);
