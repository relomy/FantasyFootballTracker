using System.Reflection;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests.Architecture;

/// <summary>
/// Enforces ADR-0005 (as amended) and ADR-0003: the Owned-by-me matcher is the single place the
/// caller's identity is compared, so it is the only production type that may depend on
/// <see cref="IMyTeamIdentity"/>; providers in particular only report owner tokens. Its one
/// implementation, <see cref="MyTeamIdentity"/>, is the only other exemption: any other implementer
/// is flagged. Compiler-generated types (lambda closures, state machines) count against the type
/// that declares them, so a minimal-API endpoint taking the seam fails as <c>Program</c>. Generic
/// DI registration declares no member, so the composition root needs no exemption. Runtime service
/// location (<c>GetRequiredService&lt;IMyTeamIdentity&gt;()</c>) is invisible here.
/// </summary>
public sealed class IdentitySeamArchitectureTests
{
    private const string Adr = "docs/adr/0005-identity-aware-ownership.md";

    // Reflection scope: every member a type declares itself, whatever its visibility.
    private const BindingFlags OwnMembersOfAnyVisibility =
        BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    private const BindingFlags NestedOfAnyVisibility = BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Assembly[] ProductionAssemblies =
    [
        typeof(OwnedByMeMatcher).Assembly, // Application
        typeof(MyTeamIdentity).Assembly, // Infrastructure
        typeof(Program).Assembly, // Api
    ];

    private sealed record Violation(Type Owner, string Member);

    [Fact]
    public void Only_OwnedByMeMatcher_depends_on_IMyTeamIdentity()
    {
        var violations = FindViolations(ProductionAssemblies.SelectMany(a => a.GetTypes()));

        Assert.True(
            violations.Count == 0,
            $"Only {nameof(OwnedByMeMatcher)} may depend on {nameof(IMyTeamIdentity)}; it is the one "
                + $"owned-by-me decision seam ({Adr}, Amendment 2026-12-05). Route the comparison "
                + $"through {nameof(OwnedByMeMatcher)} instead. Offending members:{Environment.NewLine}"
                + string.Join(
                    Environment.NewLine,
                    violations.Select(v => $"{v.Owner.FullName}.{v.Member}")
                )
        );
    }

    [Fact]
    public void Scan_covers_every_production_assembly_reachable_from_the_Api()
    {
        // A new production project fails here until it is added to ProductionAssemblies.
        Assert.Equal(
            ReachableProductionAssemblyNames(typeof(Program).Assembly),
            ProductionAssemblies.Select(a => a.GetName().Name!).Order()
        );
    }

    [Fact]
    public void Scan_sees_the_matchers_own_dependency()
    {
        // Guards against a vacuous pass: the scan must find the one allowed dependency.
        Assert.NotEmpty(DependencyMembers(typeof(OwnedByMeMatcher)));
    }

    [Theory]
    [InlineData(typeof(ViaConstructorParameter))]
    [InlineData(typeof(ViaField))]
    [InlineData(typeof(ViaProperty))]
    [InlineData(typeof(ViaMethodReturn))]
    [InlineData(typeof(ViaMethodParameter))]
    [InlineData(typeof(ViaGenericArgument))]
    [InlineData(typeof(ViaArrayElement))]
    [InlineData(typeof(ViaBaseType))]
    [InlineData(typeof(ViaInterface))]
    [InlineData(typeof(ViaPrimaryConstructor))]
    [InlineData(typeof(ViaPositionalRecord))]
    [InlineData(typeof(ViaNestedType))]
    [InlineData(typeof(ViaEndpointLambdaParameter))]
    [InlineData(typeof(ViaLambdaCapture))]
    [InlineData(typeof(ViaSeamImplementation))]
    public void Checker_flags_every_dependency_shape_against_its_outermost_type(Type probe)
    {
        var violations = FindViolations(AllTypesIn(probe));

        Assert.Equal([probe], violations.Select(v => v.Owner).Distinct());
    }

    [Theory]
    [InlineData(typeof(Unrelated))]
    [InlineData(typeof(GenericRegistration))]
    public void Checker_accepts_unrelated_types_and_generic_registration(Type probe)
    {
        Assert.Empty(FindViolations(AllTypesIn(probe)));
    }

    private static List<Violation> FindViolations(IEnumerable<Type> types) =>
        types
            .Where(t => !IsExempt(Outermost(t)))
            .SelectMany(t => DependencyMembers(t).Select(m => new Violation(Outermost(t), m)))
            .Distinct()
            .ToList();

    private static bool IsExempt(Type type) =>
        type == typeof(OwnedByMeMatcher) || type == typeof(MyTeamIdentity);

    // Api plus every non-test FantasyFootball.* assembly it references, transitively.
    private static List<string> ReachableProductionAssemblyNames(Assembly root)
    {
        var seen = new HashSet<string> { root.GetName().Name! };
        var pending = new Queue<Assembly>([root]);
        while (pending.TryDequeue(out var assembly))
        {
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (
                    reference.Name!.StartsWith("FantasyFootball.", StringComparison.Ordinal)
                    && !reference.Name.EndsWith(".Tests", StringComparison.Ordinal)
                    && seen.Add(reference.Name)
                )
                {
                    pending.Enqueue(Assembly.Load(reference));
                }
            }
        }
        return seen.Order().ToList();
    }

    // A closure, state machine or nested type belongs to the type that declares it.
    private static Type Outermost(Type type) =>
        type.DeclaringType is { } outer ? Outermost(outer) : type;

    private static IEnumerable<Type> AllTypesIn(Type type) =>
        type.GetNestedTypes(NestedOfAnyVisibility).SelectMany(AllTypesIn).Prepend(type);

    private static IEnumerable<string> DependencyMembers(Type type) =>
        TypeLevelDependencies(type)
            .Concat(DataMemberDependencies(type))
            .Concat(InvokableDependencies(type));

    private static IEnumerable<string> TypeLevelDependencies(Type type) =>
        type.GetInterfaces()
            .Where(Mentions)
            .Select(i => $"implements {i.Name}")
            .Concat(type.BaseType is { } b && Mentions(b) ? [$"base {b.Name}"] : []);

    private static IEnumerable<string> DataMemberDependencies(Type type) =>
        type.GetFields(OwnMembersOfAnyVisibility)
            .Where(f => Mentions(f.FieldType))
            .Select(f => $"field {f.Name}")
            .Concat(
                type.GetProperties(OwnMembersOfAnyVisibility)
                    .Where(p => Mentions(p.PropertyType))
                    .Select(p => $"property {p.Name}")
            );

    // Constructors cover primary constructors and positional records; methods cover endpoint
    // lambdas, which compile to methods on closure types. Property accessors are reported as
    // their property.
    private static IEnumerable<string> InvokableDependencies(Type type)
    {
        var accessors = type.GetProperties(OwnMembersOfAnyVisibility)
            .SelectMany(p => p.GetAccessors(nonPublic: true))
            .ToHashSet();
        var parameters = type.GetConstructors(OwnMembersOfAnyVisibility)
            .Cast<MethodBase>()
            .Concat(type.GetMethods(OwnMembersOfAnyVisibility).Where(m => !accessors.Contains(m)))
            .SelectMany(m => m.GetParameters().Where(p => Mentions(p.ParameterType)))
            .Select(p => $"{p.Member.Name}({p.Name})");
        var returns = type.GetMethods(OwnMembersOfAnyVisibility)
            .Where(m => !accessors.Contains(m) && Mentions(m.ReturnType))
            .Select(m => $"{m.Name} returns");
        return parameters.Concat(returns);
    }

    // Also catches wrapped dependencies such as Func<IMyTeamIdentity>, IMyTeamIdentity[] and
    // by-ref (out) parameters.
    private static bool Mentions(Type type) =>
        type == typeof(IMyTeamIdentity)
        || (type.GetElementType() is { } element && Mentions(element))
        || (type.IsGenericType && type.GetGenericArguments().Any(Mentions));
}

// Probes: top-level (file-scoped) so each is its own outermost type, as a production type would be.

file sealed class ViaConstructorParameter
{
    public ViaConstructorParameter(IMyTeamIdentity identity) => _ = identity;
}

file sealed class ViaField
{
    private readonly IMyTeamIdentity? _identity;

    public ViaField(IMyTeamIdentity? identity) => _identity = identity;

    public bool Has => _identity is not null;
}

file sealed class ViaProperty
{
    public IMyTeamIdentity? Identity { get; set; }
}

file static class ViaMethodReturn
{
    public static IMyTeamIdentity? Get() => null;
}

file static class ViaMethodParameter
{
    public static bool Has(IMyTeamIdentity? identity) => identity is not null;
}

file sealed class ViaGenericArgument
{
    public List<IMyTeamIdentity>? Identities { get; set; }
}

file sealed class ViaArrayElement
{
    public IMyTeamIdentity[]? Identities { get; set; }
}

// Members use T so the generics are real; they are inherited, and the checker reads declared members
// only, so the probes below are still flagged purely through the closed base type or interface.
file class GenericBase<T>
{
    public T? Value { get; set; }
}

file sealed class ViaBaseType : GenericBase<IMyTeamIdentity>;

file interface IGenericContract<T>
{
    T? Create() => default;
}

file sealed class ViaInterface : IGenericContract<IMyTeamIdentity>;

file sealed class ViaPrimaryConstructor(IMyTeamIdentity identity)
{
    public Task<string?> Token() => identity.GetIdentityTokenAsync("sleeper");
}

file sealed record ViaPositionalRecord(IMyTeamIdentity Identity);

file sealed class ViaNestedType
{
    // Exposed so Inner is used; its type does not mention the seam, so Inner alone carries the dependency.
    public Inner? Nested { get; set; }

    public sealed class Inner(IMyTeamIdentity identity)
    {
        public Task<string?> Token() => identity.GetIdentityTokenAsync("sleeper");
    }
}

// Mirrors a minimal-API endpoint in Program.cs: the lambda compiles to a method on a closure type.
file static class ViaEndpointLambdaParameter
{
    public static Delegate Endpoint() =>
        async Task<string?> ([FromServices] IMyTeamIdentity identity, CancellationToken ct) =>
            await identity.GetIdentityTokenAsync("sleeper", ct);
}

// The identity is located at runtime, so only the closure's captured field mentions the type.
file static class ViaLambdaCapture
{
    public static Func<Task<string?>> Capture(IServiceProvider services)
    {
        var identity = services.GetRequiredService<IMyTeamIdentity>();
        return () => identity.GetIdentityTokenAsync("sleeper");
    }
}

// Any implementer other than MyTeamIdentity, such as a provider that also implemented the seam.
file sealed class ViaSeamImplementation : IMyTeamIdentity
{
    public Task<string?> GetIdentityTokenAsync(string provider, CancellationToken ct = default) =>
        Task.FromResult<string?>(null);
}

file sealed class Unrelated
{
    public string Name { get; set; } = "";
}

// Mirrors Program.cs: registering the seam through generic DI calls declares no dependency.
file static class GenericRegistration
{
    public static IServiceCollection Register(IServiceCollection services) =>
        services.AddSingleton<IMyTeamIdentity, MyTeamIdentity>();
}
