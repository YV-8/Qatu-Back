using System.Text.Json.Serialization;

namespace qatu_Backend.Bussiness.Dtos;

public sealed record ApiErrorDto(
    string Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyCollection<ValidationErrorDetailDto>? Details = null);

public sealed record ValidationErrorDetailDto(string Field, string Issue);