using System.Reflection;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Tests.Architecture;

/// <summary>
/// ADR 0003: ownership is decided in one place (<c>OwnedByMeMatcher</c>); providers only report
/// owner tokens and must never know who "me" is. Written against the type, not a method name.
/// </summary>
public sealed class ProviderIdentityDependencyRuleTests
{
    private const string ProvidersNamespacePrefix = "FantasyFootball.Infrastructure.Providers.";

    private const BindingFlags AllDeclaredIncludingPrivateAndStatic =
        BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    [Fact]
    public void Provider_types_do_not_depend_on_IMyTeamIdentity()
    {
        var providerTypes = typeof(SleeperProvider)
            .Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith(ProvidersNamespacePrefix) == true)
            .ToList();
        Assert.NotEmpty(providerTypes);

        Assert.Empty(FindTypesDependingOn(providerTypes, typeof(IMyTeamIdentity)));
    }

    [Theory]
    [InlineData(typeof(ViaConstructorParameter))]
    [InlineData(typeof(ViaField))]
    [InlineData(typeof(ViaProperty))]
    [InlineData(typeof(ViaMethodReturn))]
    [InlineData(typeof(ViaGenericArgument))]
    [InlineData(typeof(ViaArrayElement))]
    [InlineData(typeof(ViaBaseType))]
    [InlineData(typeof(ViaInterface))]
    public void Checker_flags_every_way_of_depending_on_the_type(Type fixture)
    {
        Assert.Equal([fixture], FindTypesDependingOn([fixture], typeof(IMyTeamIdentity)));
    }

    [Fact]
    public void Checker_ignores_unrelated_types()
    {
        Assert.Empty(FindTypesDependingOn([typeof(Unrelated)], typeof(IMyTeamIdentity)));
    }

    private static List<Type> FindTypesDependingOn(IEnumerable<Type> types, Type target) =>
        types
            .Where(type => DependencyTypes(type).Any(dependency => Mentions(dependency, target)))
            .ToList();

    private static IEnumerable<Type> DependencyTypes(Type type)
    {
        if (type.BaseType is { } baseType)
        {
            yield return baseType;
        }
        foreach (var implemented in type.GetInterfaces())
        {
            yield return implemented;
        }
        foreach (var field in type.GetFields(AllDeclaredIncludingPrivateAndStatic))
        {
            yield return field.FieldType;
        }
        foreach (var property in type.GetProperties(AllDeclaredIncludingPrivateAndStatic))
        {
            yield return property.PropertyType;
        }

        var invokables = type.GetConstructors(AllDeclaredIncludingPrivateAndStatic)
            .Cast<MethodBase>()
            .Concat(type.GetMethods(AllDeclaredIncludingPrivateAndStatic));
        foreach (var member in invokables)
        {
            foreach (var parameter in member.GetParameters())
            {
                yield return parameter.ParameterType;
            }
            if (member is MethodInfo method)
            {
                yield return method.ReturnType;
            }
        }
    }

    private static bool Mentions(Type candidate, Type target) =>
        candidate == target
        || (candidate.HasElementType && Mentions(candidate.GetElementType()!, target))
        || candidate.GetGenericArguments().Any(argument => Mentions(argument, target));

    private sealed class ViaConstructorParameter
    {
        public ViaConstructorParameter(IMyTeamIdentity identity) => _ = identity;
    }

    private sealed class ViaField
    {
        private readonly IMyTeamIdentity? _identity = null;

        public bool Has => _identity is not null;
    }

    private sealed class ViaProperty
    {
        public IMyTeamIdentity? Identity { get; set; }
    }

    private sealed class ViaMethodReturn
    {
        public static IMyTeamIdentity? Get() => null;
    }

    private sealed class ViaGenericArgument
    {
        public List<IMyTeamIdentity>? Identities { get; set; }
    }

    private sealed class ViaArrayElement
    {
        public IMyTeamIdentity[]? Identities { get; set; }
    }

    private class GenericBase<T>;

    private sealed class ViaBaseType : GenericBase<IMyTeamIdentity>;

    private interface IGenericContract<T>;

    private sealed class ViaInterface : IGenericContract<IMyTeamIdentity>;

    private sealed class Unrelated
    {
        public string Name { get; set; } = "";
    }
}
