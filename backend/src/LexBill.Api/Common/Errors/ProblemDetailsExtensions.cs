namespace LexBill.Api.Common.Errors;

public static class ProblemDetailsExtensions
{
    public static IResult ToHttpResult(this DomainError error)
    {
        var extensions = new Dictionary<string, object?>
        {
            ["code"] = error.Code,
        };

        if (error.FieldErrors is { Count: > 0 })
        {
            extensions["errors"] = error.FieldErrors;
        }

        return Results.Problem(
            title: GetTitle(error.StatusCode),
            detail: error.Message,
            statusCode: error.StatusCode,
            extensions: extensions);
    }

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
    {
        if (result.IsSuccess)
        {
            return onSuccess is not null ? onSuccess(result.Value!) : Results.Ok(result.Value);
        }

        return result.Error!.ToHttpResult();
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        422 => "Unprocessable Entity",
        _ => "An error occurred",
    };
}
