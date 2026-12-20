using FluentValidation;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using LexBill.Api.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Auth;

public static class AuthEndpoints
{
    public const string AuthRateLimitPolicy = "auth";

    private static readonly string[] DefaultPracticeAreas =
    [
        "Corporate & Commercial",
        "Litigation",
        "Family Law",
        "Real Estate",
        "Employment & Labor",
        "Intellectual Property",
    ];

    private static readonly (string Name, bool IsWon, bool IsLost)[] DefaultLeadStages =
    [
        ("New Inquiry", false, false),
        ("Consultation Scheduled", false, false),
        ("Proposal Sent", false, false),
        ("Retained", true, false),
        ("Lost", false, true),
    ];

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register-firm", RegisterFirmAsync)
            .WithName("RegisterFirm")
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy);

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy);

        group.MapPost("/demo-login", DemoLoginAsync)
            .WithName("DemoLogin")
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("Refresh")
            .AllowAnonymous()
            .RequireRateLimiting(AuthRateLimitPolicy);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .AllowAnonymous();

        group.MapGet("/me", MeAsync)
            .WithName("GetCurrentUser")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    private static async Task<IResult> RegisterFirmAsync(
        RegisterFirmRequest request,
        IValidator<RegisterFirmRequest> validator,
        AppDbContext db,
        UserManager<AppUser> userManager,
        JwtTokenService tokenService,
        IClock clock,
        IHostEnvironment env,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(normalizedEmail) is not null)
        {
            return DomainError.Conflict(
                "auth.email_in_use",
                "An account with this email address already exists.").ToHttpResult();
        }

        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var firm = new Firm
        {
            Id = Guid.NewGuid(),
            Name = request.FirmName.Trim(),
            AccentColorHex = "#1E3A5F",
            CurrencyCode = "USD",
            TaxLabel = "Tax",
            TaxPercent = 0m,
            TimeIncrementHours = 0.10m,
            InvoicePrefix = "INV-",
            PaymentTermsDays = 30,
            IsDemo = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Firms.Add(firm);

        for (var i = 0; i < DefaultPracticeAreas.Length; i++)
        {
            db.PracticeAreas.Add(new PracticeArea
            {
                Id = Guid.NewGuid(),
                FirmId = firm.Id,
                Name = DefaultPracticeAreas[i],
                IsActive = true,
                SortOrder = i + 1,
                CreatedAt = now,
            });
        }

        for (var i = 0; i < DefaultLeadStages.Length; i++)
        {
            var (name, isWon, isLost) = DefaultLeadStages[i];
            db.LeadStages.Add(new LeadStage
            {
                Id = Guid.NewGuid(),
                FirmId = firm.Id,
                Name = name,
                SortOrder = i + 1,
                IsWon = isWon,
                IsLost = isLost,
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            FirmId = firm.Id,
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = request.FullName.Trim(),
            Role = AuthPolicies.FirmAdmin,
            IsActive = true,
            CreatedAt = now,
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);

            if (createResult.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return DomainError.Conflict(
                    "auth.email_in_use",
                    "An account with this email address already exists.").ToHttpResult();
            }

            var fieldErrors = new Dictionary<string, string[]>
            {
                ["password"] = createResult.Errors.Select(e => e.Description).ToArray(),
            };
            return DomainError.Validation("Unable to create user account.", fieldErrors).ToHttpResult();
        }

        var rawRefreshToken = tokenService.GenerateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            FirmId = firm.Id,
            UserId = user.Id,
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = tokenService.HashToken(rawRefreshToken),
            ExpiresAt = tokenService.GetRefreshTokenExpiry(),
            CreatedAt = now,
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var accessToken = tokenService.CreateAccessToken(user, firm);
        tokenService.AppendAuthCookies(httpContext, accessToken, rawRefreshToken, env.IsDevelopment());

        return Results.Created("/api/auth/me", ToResponse(user, firm));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        IValidator<LoginRequest> validator,
        AppDbContext db,
        UserManager<AppUser> userManager,
        JwtTokenService tokenService,
        IClock clock,
        IHostEnvironment env,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !user.IsActive || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            return DomainError.Unauthorized(
                "auth.invalid_credentials",
                "Invalid email or password.").ToHttpResult();
        }

        var firm = await db.Firms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == user.FirmId, ct);
        if (firm is null)
        {
            return DomainError.Unauthorized(
                "auth.invalid_credentials",
                "Invalid email or password.").ToHttpResult();
        }

        var now = clock.UtcNow;
        var rawRefreshToken = tokenService.GenerateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            FirmId = firm.Id,
            UserId = user.Id,
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = tokenService.HashToken(rawRefreshToken),
            ExpiresAt = tokenService.GetRefreshTokenExpiry(),
            CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);

        var accessToken = tokenService.CreateAccessToken(user, firm);
        tokenService.AppendAuthCookies(httpContext, accessToken, rawRefreshToken, env.IsDevelopment());

        return Results.Ok(ToResponse(user, firm));
    }

    private static readonly HashSet<string> AllowedDemoRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        AuthPolicies.FirmAdmin,
        AuthPolicies.Attorney,
        AuthPolicies.Billing,
    };

    private static async Task<IResult> DemoLoginAsync(
        DemoLoginRequest request,
        DemoFirmSeeder seeder,
        AppDbContext db,
        JwtTokenService tokenService,
        IClock clock,
        IHostEnvironment env,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var requestedRole = request.Role?.Trim() ?? string.Empty;
        if (!AllowedDemoRoles.Contains(requestedRole))
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>
                {
                    ["role"] = ["Role must be one of: FirmAdmin, Attorney, Billing."],
                }).ToHttpResult();
        }

        var canonicalRole = AllowedDemoRoles.First(r => string.Equals(r, requestedRole, StringComparison.OrdinalIgnoreCase));
        var demoFirmId = await seeder.SeedIfMissingAsync(ct);

        var firm = await db.Firms.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == demoFirmId && f.IsDemo, ct);
        if (firm is null)
        {
            return DomainError.NotFound("demo.not_found", "Demo firm is not available.").ToHttpResult();
        }

        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.FirmId == firm.Id && u.IsActive && u.Role == canonicalRole, ct);
        if (user is null)
        {
            return DomainError.NotFound("demo.user_not_found", $"Demo account for role '{canonicalRole}' was not found.").ToHttpResult();
        }

        var now = clock.UtcNow;
        var rawRefreshToken = tokenService.GenerateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            FirmId = firm.Id,
            UserId = user.Id,
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = tokenService.HashToken(rawRefreshToken),
            ExpiresAt = tokenService.GetRefreshTokenExpiry(),
            CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);

        var accessToken = tokenService.CreateAccessToken(user, firm);
        tokenService.AppendAuthCookies(httpContext, accessToken, rawRefreshToken, env.IsDevelopment());

        return Results.Ok(ToResponse(user, firm));
    }

    private static async Task<IResult> RefreshAsync(
        AppDbContext db,
        JwtTokenService tokenService,
        IClock clock,
        IHostEnvironment env,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (!httpContext.Request.Cookies.TryGetValue(JwtTokenService.RefreshCookieName, out var rawToken) ||
            string.IsNullOrWhiteSpace(rawToken))
        {
            return DomainError.Unauthorized(
                "auth.missing_refresh_token",
                "Refresh token is missing.").ToHttpResult();
        }

        var tokenHash = tokenService.HashToken(rawToken);
        var existingToken = await db.RefreshTokens
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (existingToken is null)
        {
            tokenService.ClearAuthCookies(httpContext, env.IsDevelopment());
            return DomainError.Unauthorized(
                "auth.invalid_refresh_token",
                "Refresh token is invalid.").ToHttpResult();
        }

        var now = clock.UtcNow;

        if (existingToken.RevokedAt is not null)
        {
            // Reuse detected: revoke all active tokens in the family.
            var familyTokens = await db.RefreshTokens
                .Where(t => t.TokenFamilyId == existingToken.TokenFamilyId && t.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var token in familyTokens)
            {
                token.RevokedAt = now;
            }

            await db.SaveChangesAsync(ct);
            tokenService.ClearAuthCookies(httpContext, env.IsDevelopment());

            return DomainError.Unauthorized(
                "auth.refresh_token_reused",
                "Refresh token reuse detected. Please sign in again.").ToHttpResult();
        }

        if (existingToken.ExpiresAt <= now)
        {
            existingToken.RevokedAt = now;
            await db.SaveChangesAsync(ct);
            tokenService.ClearAuthCookies(httpContext, env.IsDevelopment());

            return DomainError.Unauthorized(
                "auth.refresh_token_expired",
                "Refresh token has expired.").ToHttpResult();
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == existingToken.UserId, ct);
        var firm = await db.Firms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == existingToken.FirmId, ct);

        if (user is null || !user.IsActive || firm is null)
        {
            existingToken.RevokedAt = now;
            await db.SaveChangesAsync(ct);
            tokenService.ClearAuthCookies(httpContext, env.IsDevelopment());

            return DomainError.Unauthorized(
                "auth.user_inactive",
                "User account is inactive.").ToHttpResult();
        }

        var nextRawRefreshToken = tokenService.GenerateRefreshToken();
        var nextToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            FirmId = firm.Id,
            UserId = user.Id,
            TokenFamilyId = existingToken.TokenFamilyId,
            TokenHash = tokenService.HashToken(nextRawRefreshToken),
            ExpiresAt = tokenService.GetRefreshTokenExpiry(),
            CreatedAt = now,
        };

        existingToken.RevokedAt = now;
        existingToken.ReplacedByTokenId = nextToken.Id;

        db.RefreshTokens.Add(nextToken);
        await db.SaveChangesAsync(ct);

        var accessToken = tokenService.CreateAccessToken(user, firm);
        tokenService.AppendAuthCookies(httpContext, accessToken, nextRawRefreshToken, env.IsDevelopment());

        return Results.Ok(ToResponse(user, firm));
    }

    private static async Task<IResult> LogoutAsync(
        AppDbContext db,
        JwtTokenService tokenService,
        IClock clock,
        IHostEnvironment env,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (httpContext.Request.Cookies.TryGetValue(JwtTokenService.RefreshCookieName, out var rawToken) &&
            !string.IsNullOrWhiteSpace(rawToken))
        {
            var tokenHash = tokenService.HashToken(rawToken);
            var existingToken = await db.RefreshTokens
                .SingleOrDefaultAsync(t => t.TokenHash == tokenHash && t.RevokedAt == null, ct);

            if (existingToken is not null)
            {
                existingToken.RevokedAt = clock.UtcNow;
                await db.SaveChangesAsync(ct);
            }
        }

        tokenService.ClearAuthCookies(httpContext, env.IsDevelopment());
        return Results.NoContent();
    }

    private static async Task<IResult> MeAsync(
        ITenantContext tenantContext,
        AppDbContext db,
        CancellationToken ct)
    {
        var userId = tenantContext.RequireUserId();
        var firmId = tenantContext.RequireFirmId();

        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId && u.FirmId == firmId, ct);
        var firm = await db.Firms.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == firmId, ct);

        if (user is null || !user.IsActive || firm is null)
        {
            return DomainError.Unauthorized(
                "auth.invalid_session",
                "Authentication session is no longer valid.").ToHttpResult();
        }

        return Results.Ok(ToResponse(user, firm));
    }

    private static AuthUserResponse ToResponse(AppUser user, Firm firm) => new(
        Id: user.Id,
        Email: user.Email ?? string.Empty,
        FullName: user.FullName,
        Role: user.Role,
        Firm: new FirmSummaryDto(
            Id: firm.Id,
            Name: firm.Name,
            AccentColorHex: firm.AccentColorHex,
            CurrencyCode: firm.CurrencyCode,
            TimeIncrementHours: firm.TimeIncrementHours,
            IsDemo: firm.IsDemo));
}
