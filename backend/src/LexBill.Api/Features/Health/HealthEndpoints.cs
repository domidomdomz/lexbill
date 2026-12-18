using LexBill.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Health;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }))
            .WithName("GetHealth")
            .AllowAnonymous();

        app.MapGet("/api/health/ready", async (AppDbContext db, CancellationToken ct) =>
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
                return Results.Ok(new { status = "ready" });
            }
            catch (Exception)
            {
                return Results.Problem(
                    title: "Service Unavailable",
                    detail: "Database readiness check failed.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        })
            .WithName("GetHealthReady")
            .AllowAnonymous();

        return app;
    }
}
