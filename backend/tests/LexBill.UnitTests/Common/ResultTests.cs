using System.Security.Claims;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LexBill.UnitTests.Common;

public class ResultTests
{
    [Fact]
    public void Success_holds_value_and_is_marked_successful()
    {
        var result = Result<int>.Success(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_holds_domain_error_with_expected_status_code()
    {
        var result = Result<int>.Failure(DomainError.Conflict("invoice.void_blocked", "Invoice has active payments."));
        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.Error!.StatusCode);
        Assert.Equal("invoice.void_blocked", result.Error.Code);
    }

    [Fact]
    public void ToHttpResult_maps_domain_error_to_problem_details_with_code_and_field_errors()
    {
        var fieldErrors = new Dictionary<string, string[]>
        {
            ["email"] = ["Email is required."],
        };
        var error = DomainError.Validation("Validation failed.", fieldErrors);

        var httpResult = error.ToHttpResult();

        var problem = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(400, problem.StatusCode);
        Assert.Equal("Validation failed.", problem.ProblemDetails.Detail);
        Assert.Equal("validation_error", problem.ProblemDetails.Extensions["code"]);
        Assert.Same(fieldErrors, problem.ProblemDetails.Extensions["errors"]);
    }

    [Fact]
    public void HttpTenantContext_extracts_claims_from_http_context()
    {
        var firmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(HttpTenantContext.FirmIdClaim, firmId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, AuthPolicies.FirmAdmin),
            new Claim(HttpTenantContext.IsDemoClaim, "true"),
        };
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")),
        };
        var accessor = new HttpContextAccessor { HttpContext = httpContext };

        var tenant = new HttpTenantContext(accessor);

        Assert.Equal(firmId, tenant.FirmId);
        Assert.Equal(userId, tenant.UserId);
        Assert.Equal(AuthPolicies.FirmAdmin, tenant.Role);
        Assert.True(tenant.IsDemo);
        Assert.Equal(firmId, tenant.RequireFirmId());
        Assert.Equal(userId, tenant.RequireUserId());
    }

    [Fact]
    public void HttpTenantContext_throws_when_required_ids_are_missing()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var tenant = new HttpTenantContext(accessor);

        Assert.Null(tenant.FirmId);
        Assert.Null(tenant.UserId);
        Assert.False(tenant.IsDemo);
        Assert.Throws<InvalidOperationException>(() => tenant.RequireFirmId());
        Assert.Throws<InvalidOperationException>(() => tenant.RequireUserId());
    }
}
