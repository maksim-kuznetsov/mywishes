namespace MyWishes.Api.Common;

/// <summary>Единый формат ошибок API: { error: { code, message, fields? } }.</summary>
public static class ApiError
{
    public static IResult Of(int statusCode, string code, string message) =>
        Results.Json(new ErrorEnvelope(new ErrorBody(code, message)), statusCode: statusCode);

    public static IResult Validation(IDictionary<string, string[]> fields) =>
        Results.Json(
            new ValidationEnvelope(new ValidationBody("validation_failed", "Validation failed", fields)),
            statusCode: StatusCodes.Status400BadRequest);

    private sealed record ErrorBody(string Code, string Message);
    private sealed record ErrorEnvelope(ErrorBody Error);
    private sealed record ValidationBody(string Code, string Message, IDictionary<string, string[]> Fields);
    private sealed record ValidationEnvelope(ValidationBody Error);
}
