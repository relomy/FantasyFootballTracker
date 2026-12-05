using System.Reflection;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Identity;

namespace FantasyFootball.Api.Tests.Architecture;

/// <summary>
/// Enforces ADR-0005 (as amended): the Owned-by-me matcher is the single place the caller's identity
/// is compared, so it is the only production type that may depend on <see cref="IMyTeamIdentity"/>.
/// Implementations of the seam are exempt. The composition root registers the seam through generic
/// DI calls, which declare no constructor parameter, field or property, so it needs no exemption.
/// </summary>
public class IdentitySeamArchitectureTests
{
    private const string Adr = "docs/adr/0005-identity-aware-ownership.md";

    private static readonly Assembly[] ProductionAssemblies =
    [
        typeof(OwnedByMeMatcher).Assembly, // Application
        typeof(MyTeamIdentity).Assembly, // Infrastructure
        typeof(Program).Assembly, // Api
    ];

    [Fact]
    public void Only_The_Owned_By_Me_Matcher_Depends_On_The_Identity_Seam()
    {
        var violations = FindViolations(ProductionAssemblies.SelectMany(a => a.GetTypes()));

        Assert.True(
            violations.Count == 0,
            $"Only {nameof(OwnedByMeMatcher)} may depend on {nameof(IMyTeamIdentity)}; it is the one "
                + $"owned-by-me decision seam ({Adr}, Amendment 2026-12-05). Route the comparison "
                + $"through {nameof(OwnedByMeMatcher)} instead. Offending members:{Environment.NewLine}"
                + string.Join(Environment.NewLine, violations)
        );
    }

    [Fact]
    public void The_Scan_Sees_The_Matchers_Own_Dependency()
    {
        // Guards against a vacuous pass: the scan must find the one allowed dependency.
        Assert.NotEmpty(DependencyMembers(typeof(OwnedByMeMatcher)));
    }

    [Theory]
    [InlineData(typeof(PrimaryConstructorProbe))]
    [InlineData(typeof(PositionalRecordProbe))]
    [InlineData(typeof(FieldProbe))]
    [InlineData(typeof(PropertyProbe))]
    [InlineData(typeof(WrappedDependencyProbe))]
    [InlineData(typeof(NestedTypeProbe))]
    public void Every_Dependency_Shape_Is_Reported(Type probe)
    {
        var violations = FindViolations(AllTypesIn(probe));

        Assert.NotEmpty(violations);
        Assert.All(violations, v => Assert.StartsWith($"{probe.FullName}.", v));
    }

    [Fact]
    public void Implementations_Of_The_Seam_Are_Exempt()
    {
        Assert.Empty(FindViolations(AllTypesIn(typeof(SeamImplementationProbe))));
    }

    private static List<string> FindViolations(IEnumerable<Type> types) =>
        types
            .Where(t => !IsExempt(Outermost(t)))
            .SelectMany(t => DependencyMembers(t).Select(m => $"{Outermost(t).FullName}.{m}"))
            .Distinct()
            .ToList();

    private static bool IsExempt(Type type) =>
        type == typeof(OwnedByMeMatcher) || typeof(IMyTeamIdentity).IsAssignableFrom(type);

    // A closure, state machine or nested type belongs to the type that declares it.
    private static Type Outermost(Type type) =>
        type.DeclaringType is { } outer ? Outermost(outer) : type;

    private static IEnumerable<Type> AllTypesIn(Type type) =>
        type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
            .SelectMany(AllTypesIn)
            .Prepend(type);

    private const BindingFlags Declared =
        BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    // Constructor parameters cover primary constructors and positional records; fields cover
    // captured primary-constructor parameters and backing fields.
    private static IEnumerable<string> DependencyMembers(Type type) =>
        type.GetConstructors(Declared)
            .SelectMany(c => c.GetParameters())
            .Where(p => Mentions(p.ParameterType))
            .Select(p => $"ctor({p.Name})")
            .Concat(
                type.GetFields(Declared)
                    .Where(f => Mentions(f.FieldType))
                    .Select(f => $"field {f.Name}")
            )
            .Concat(
                type.GetProperties(Declared)
                    .Where(p => Mentions(p.PropertyType))
                    .Select(p => $"property {p.Name}")
            );

    // Also catches wrapped dependencies such as Func<IMyTeamIdentity> or IMyTeamIdentity[].
    private static bool Mentions(Type type) =>
        type == typeof(IMyTeamIdentity)
        || (type.GetElementType() is { } element && Mentions(element))
        || (type.IsGenericType && type.GetGenericArguments().Any(Mentions));
}

// Probes: top-level (file-scoped) so each is its own outermost type, as a production type would be.

file sealed class PrimaryConstructorProbe(IMyTeamIdentity identity)
{
    public Task<string?> Token() => identity.GetIdentityTokenAsync("sleeper");
}

file sealed record PositionalRecordProbe(IMyTeamIdentity Identity);

file sealed class FieldProbe
{
    public IMyTeamIdentity? Identity;

    public void Use(IMyTeamIdentity identity) => Identity = identity;
}

file sealed class PropertyProbe
{
    public IMyTeamIdentity? Identity { get; init; }
}

file sealed class WrappedDependencyProbe(Func<IMyTeamIdentity> identity)
{
    public IMyTeamIdentity Resolve() => identity();
}

file sealed class NestedTypeProbe
{
    public sealed class Inner(IMyTeamIdentity identity)
    {
        public IMyTeamIdentity Identity => identity;
    }

    public static Inner Wrap(IMyTeamIdentity identity) => new(identity);
}

file sealed class SeamImplementationProbe(IMyTeamIdentity inner) : IMyTeamIdentity
{
    public Task<string?> GetIdentityTokenAsync(string provider, CancellationToken ct = default) =>
        inner.GetIdentityTokenAsync(provider, ct);
}
