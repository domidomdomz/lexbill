using LexBill.Api.Common.Errors;

namespace LexBill.Api.Common.Auth;

public sealed class CsrfOriginMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    private readonly HashSet<string> _allowedOrigins = new(
        (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            .Select(NormalizeOrigin)
            .Where(o => o is not null)!,
        StringComparer.OrdinalIgnoreCase);

    public async Task InvokeAsync(HttpContext context)
    {
        if (MutatingMethods.Contains(context.Request.Method))
        {
            var requestOrigin = ExtractRequestOrigin(context.Request);
            var sameOrigin = $"{context.Request.Scheme}://{context.Request.Host}";

            var isAllowed = requestOrigin is not null &&
                (string.Equals(requestOrigin, sameOrigin, StringComparison.OrdinalIgnoreCase) ||
                 _allowedOrigins.Contains(requestOrigin));

            if (!isAllowed)
            {
                var result = DomainError.Forbidden(
                    "csrf.invalid_origin",
                    "Request origin is missing or not allowed.").ToHttpResult();
                await result.ExecuteAsync(context);
                return;
            }
        }

        await next(context);
    }

    private static string? ExtractRequestOrigin(HttpRequest request)
    {
        if (request.Headers.TryGetValue("Origin", out var originValues))
        {
            var origin = NormalizeOrigin(originValues.FirstOrDefault());
            if (origin is not null)
            {
                return origin;
            }
        }

        if (request.Headers.TryGetValue("Referer", out var refererValues))
        {
            return NormalizeOrigin(refererValues.FirstOrDefault());
        }

        return null;
    }

    private static string? NormalizeOrigin(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }
}
