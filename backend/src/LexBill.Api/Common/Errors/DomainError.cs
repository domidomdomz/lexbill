namespace LexBill.Api.Common.Errors;

public sealed record DomainError(
    int StatusCode,
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public static DomainError Validation(string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(400, "validation_error", message, fieldErrors);

    public static DomainError Unauthorized(string code, string message) => new(401, code, message);
    public static DomainError Forbidden(string code, string message) => new(403, code, message);
    public static DomainError NotFound(string code, string message) => new(404, code, message);
    public static DomainError Conflict(string code, string message) => new(409, code, message);
    public static DomainError Unprocessable(string code, string message) => new(422, code, message);
}
