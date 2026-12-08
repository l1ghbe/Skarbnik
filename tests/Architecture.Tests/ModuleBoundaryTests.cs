using System.Reflection;
using Skarbnik.Core;
using Skarbnik.Corporate;
using Skarbnik.FxRates;
using Skarbnik.Identity;
using Xunit;

namespace Skarbnik.Architecture.Tests;

/// <summary>
/// Enforces ADR-001: modules depend only on what the architecture allows.
/// Core is domain-agnostic and depends on no other Skarbnik assembly;
/// business modules may depend on Core, never on each other or on the hosts.
/// </summary>
public sealed class ModuleBoundaryTests
{
    private const string ProductPrefix = "Skarbnik.";

    public static TheoryData<string, string[]> AllowedDependencies => new()
    {
        { typeof(CoreModule).Assembly.GetName().Name!, [] },
        { typeof(CorporateModule).Assembly.GetName().Name!, ["Skarbnik.Core"] },
        { typeof(IdentityModule).Assembly.GetName().Name!, ["Skarbnik.Core"] },
        { typeof(FxRatesModule).Assembly.GetName().Name!, ["Skarbnik.Core"] },
    };

    [Theory]
    [MemberData(nameof(AllowedDependencies))]
    public void Module_references_only_allowed_Skarbnik_assemblies(string module, string[] allowed)
    {
        var assembly = Assembly.Load(module);

        var forbidden = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith(ProductPrefix, StringComparison.Ordinal))
            .Except(allowed, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            forbidden.Length == 0,
            $"{module} must not reference: {string.Join(", ", forbidden)}");
    }
}
