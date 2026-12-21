using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace LexBill.Api.Common.OpenApi;

public static class OpenApiEnrichment
{
    public const string CurrentApiVersion = "2026-12-01";

    public static void Configure(OpenApiOptions options)
    {
        options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;

        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "LexBill API";
            document.Info.Version = CurrentApiVersion;
            document.Info.Description =
                "Multi-tenant Law Firm CRM & Billing REST API. " +
                "Errors follow RFC 9457 application/problem+json with machine-readable code and errors fields. " +
                "Versioning: pass optional X-API-Version header (current: 2026-12-01); deprecations are signaled via RFC 8594 Deprecation and Sunset headers with at least 90 days notice. " +
                "Rate limiting: responses include RateLimit-Policy, RateLimit-Limit, RateLimit-Remaining, RateLimit-Reset, and Retry-After on HTTP 429.";
            document.Servers = [new OpenApiServer { Url = "/" }];

            document.Components ??= new OpenApiComponents();
            document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();

            document.Components.Schemas["ProblemDetails"] = BuildProblemDetailsSchema();
            document.Components.Schemas["HealthStatusResponse"] = BuildHealthStatusSchema();
            document.Components.Schemas["ApiResourceResponse"] = BuildApiResourceSchema();

            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var path = context.Description.RelativePath ?? string.Empty;
            var httpMethod = context.Description.HttpMethod ?? "GET";

            if (string.IsNullOrWhiteSpace(operation.Summary))
            {
                operation.Summary = HumanizeOperation(operation.OperationId, httpMethod, path);
            }

            if (string.IsNullOrWhiteSpace(operation.Description))
            {
                operation.Description = $"{operation.Summary} ({httpMethod} /{path.TrimStart('/')}). " +
                    "Returns structured JSON or RFC 9457 application/problem+json on error.";
            }

            operation.Parameters ??= [];
            var hasVersionHeader = operation.Parameters.Any(p =>
                string.Equals(p.Name, "X-API-Version", StringComparison.OrdinalIgnoreCase));
            if (!hasVersionHeader)
            {
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "X-API-Version",
                    In = ParameterLocation.Header,
                    Required = false,
                    Description = $"API version date header (default: {CurrentApiVersion}). Deprecations are signaled via Deprecation and Sunset response headers.",
                    Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        Default = JsonValue.Create(CurrentApiVersion),
                        Enum = [JsonValue.Create(CurrentApiVersion)],
                    },
                });
            }

            operation.Responses ??= new OpenApiResponses();
            var isHealth = path.StartsWith("api/health", StringComparison.OrdinalIgnoreCase);
            var isBinary = path.EndsWith("/pdf", StringComparison.OrdinalIgnoreCase) ||
                           path.Contains("attachments/", StringComparison.OrdinalIgnoreCase);

            foreach (var statusCode in new[] { "200", "201" })
            {
                if (operation.Responses.TryGetValue(statusCode, out var resp) &&
                    resp is OpenApiResponse concreteResp &&
                    (concreteResp.Content is null || concreteResp.Content.Count == 0))
                {
                    concreteResp.Content = new Dictionary<string, OpenApiMediaType>();
                    if (isBinary)
                    {
                        concreteResp.Content["application/octet-stream"] = new OpenApiMediaType
                        {
                            Schema = new OpenApiSchema
                            {
                                Type = JsonSchemaType.String,
                                Format = "binary",
                            },
                        };
                    }
                    else
                    {
                        var schemaRef = isHealth
                            ? new OpenApiSchemaReference("HealthStatusResponse", null)
                            : new OpenApiSchemaReference("ApiResourceResponse", null);
                        concreteResp.Content["application/json"] = new OpenApiMediaType
                        {
                            Schema = schemaRef,
                        };
                    }
                }
            }

            AddProblemResponse(operation.Responses, "400", "Bad Request — validation failed");
            AddProblemResponse(operation.Responses, "401", "Unauthorized — authentication required");
            AddProblemResponse(operation.Responses, "404", "Not Found — resource does not exist or is outside tenant scope");
            AddProblemResponse(operation.Responses, "429", "Too Many Requests — rate limit exceeded (see Retry-After header)");
            AddProblemResponse(operation.Responses, "500", "Internal Server Error");

            return Task.CompletedTask;
        });
    }

    private static void AddProblemResponse(OpenApiResponses responses, string statusCode, string description)
    {
        if (responses.ContainsKey(statusCode))
        {
            return;
        }

        responses[statusCode] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchemaReference("ProblemDetails", null),
                },
            },
        };
    }

    private static OpenApiSchema BuildProblemDetailsSchema() => new()
    {
        Type = JsonSchemaType.Object,
        Description = "RFC 9457 Problem Details error response.",
        Required = new HashSet<string> { "title", "status" },
        Properties = new Dictionary<string, IOpenApiSchema>
        {
            ["type"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "URI reference identifying the problem type." },
            ["title"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Short, human-readable summary of the problem." },
            ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32", Description = "HTTP status code." },
            ["detail"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Human-readable explanation specific to this occurrence." },
            ["code"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Machine-readable LexBill error code (e.g. validation_error, rate_limit_exceeded)." },
            ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Correlation trace identifier." },
            ["errors"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Description = "Field-level validation error messages keyed by field name.",
                AdditionalProperties = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String },
                },
            },
        },
    };

    private static OpenApiSchema BuildHealthStatusSchema() => new()
    {
        Type = JsonSchemaType.Object,
        Required = new HashSet<string> { "status" },
        Properties = new Dictionary<string, IOpenApiSchema>
        {
            ["status"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Health state (ok or ready)." },
        },
    };

    private static OpenApiSchema BuildApiResourceSchema() => new()
    {
        Type = JsonSchemaType.Object,
        Description = "Structured JSON payload returned by the endpoint.",
        AdditionalPropertiesAllowed = true,
    };

    private static string HumanizeOperation(string? operationId, string httpMethod, string relativePath)
    {
        if (!string.IsNullOrWhiteSpace(operationId))
        {
            var words = System.Text.RegularExpressions.Regex.Replace(operationId, "([a-z0-9])([A-Z])", "$1 $2");
            return words.Replace('_', ' ').Trim();
        }

        return $"{httpMethod} /{relativePath.TrimStart('/')}";
    }
}
