using System.Reflection;
using NetArchTest.Rules;

namespace LexBill.ArchTests;

public class SliceBoundaryTests
{
    private const string FeaturesRootNamespace = "LexBill.Api.Features";
    private const string DomainBillingNamespace = "LexBill.Api.Domain.Billing";
    private const string CommonNamespace = "LexBill.Api.Common";
    private const string PersistenceNamespace = "LexBill.Api.Persistence";

    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void VerticalSlices_ShouldNotDependOnOtherVerticalSlices()
    {
        var sliceNamespaces = DiscoverFeatureSliceNamespaces();
        Assert.True(sliceNamespaces.Length >= 10, $"Expected at least 10 feature slices, found {sliceNamespaces.Length}.");

        var violations = new List<string>();

        foreach (var slice in sliceNamespaces)
        {
            var otherSlices = sliceNamespaces
                .Where(other => !string.Equals(other, slice, StringComparison.Ordinal))
                .ToArray();

            var result = Types.InAssembly(ApiAssembly)
                .That()
                .ResideInNamespace(slice)
                .ShouldNot()
                .HaveDependencyOnAny(otherSlices)
                .GetResult();

            if (!result.IsSuccessful)
            {
                var failingTypes = result.FailingTypeNames is { Count: > 0 }
                    ? string.Join(", ", result.FailingTypeNames)
                    : "(unknown)";
                violations.Add($"{slice} has forbidden cross-slice dependency in: {failingTypes}");
            }
        }

        Assert.True(
            violations.Count == 0,
            "Vertical slice boundary violations detected:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void DomainBilling_ShouldNotDependOnEfCoreAspNetOrPersistence()
    {
        var billingTypes = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace(DomainBillingNamespace)
            .GetTypes()
            .ToArray();

        Assert.NotEmpty(billingTypes);

        string[] forbiddenDependencies =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            PersistenceNamespace,
            FeaturesRootNamespace,
            "QuestPDF",
            "Amazon",
        ];

        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace(DomainBillingNamespace)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenDependencies)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{DomainBillingNamespace} must stay pure (zero EF/ASP.NET/Persistence/Features dependencies). Failing types: " +
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Common_ShouldNotDependOnFeatures()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace(CommonNamespace)
            .ShouldNot()
            .HaveDependencyOn(FeaturesRootNamespace)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{CommonNamespace} must not depend on {FeaturesRootNamespace}. Failing types: " +
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Persistence_ShouldNotDependOnFeatures()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace(PersistenceNamespace)
            .ShouldNot()
            .HaveDependencyOn(FeaturesRootNamespace)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{PersistenceNamespace} must not depend on {FeaturesRootNamespace}. Failing types: " +
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    private static string[] DiscoverFeatureSliceNamespaces()
    {
        var prefix = FeaturesRootNamespace + ".";

        return ApiAssembly.GetTypes()
            .Select(t => t.Namespace)
            .Where(ns => !string.IsNullOrEmpty(ns) && ns.StartsWith(prefix, StringComparison.Ordinal))
            .Select(ns =>
            {
                var remainder = ns![prefix.Length..];
                var dotIndex = remainder.IndexOf('.');
                var sliceName = dotIndex >= 0 ? remainder[..dotIndex] : remainder;
                return prefix + sliceName;
            })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(ns => ns, StringComparer.Ordinal)
            .ToArray();
    }
}
