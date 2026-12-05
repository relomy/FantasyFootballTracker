using System.Reflection;
using System.Text.RegularExpressions;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Tests.Architecture;

/// <summary>
/// Structural rules for provider code that the compiler cannot express. Plain reflection and
/// source text keep this free of extra packages and custom analyzers.
/// </summary>
public sealed partial class ProviderArchitectureTests
{
    private static readonly Assembly Infrastructure = typeof(SleeperProvider).Assembly;

    private const string ProvidersNamespace = "FantasyFootball.Infrastructure.Providers";

    private const BindingFlags AllDeclared =
        BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    // ADR 0003: ownership is decided in one place (OwnedByMeMatcher); providers only report owner
    // tokens and must never know who "me" is.
    [Fact]
    public void Provider_types_do_not_depend_on_IMyTeamIdentity()
    {
        var violations = ProviderNamespaceTypes()
            .SelectMany(type => DependencyTypes(type).Select(dep => (type, dep)))
            .Where(pair => Mentions(pair.dep, typeof(IMyTeamIdentity)))
            .Select(pair => pair.type.FullName)
            .Distinct()
            .ToList();

        Assert.True(
            violations.Count == 0,
            $"Provider types must not depend on {nameof(IMyTeamIdentity)} (docs/adr/0003): "
                + string.Join(", ", violations)
        );
    }

    // Issue #108: a provider that swallows cancellation turns a caller's abort into fake data.
    [Fact]
    public void Provider_catch_blocks_let_OperationCanceledException_through()
    {
        var files = ProviderImplementationTypes()
            .Select(type => ProviderSourcePath(type.Name))
            .ToList();
        Assert.NotEmpty(files);

        var violations = files.SelectMany(BroadCatchesWithoutCancellationFilter).ToList();

        Assert.True(
            violations.Count == 0,
            "Broad provider catch blocks must filter out OperationCanceledException "
                + "(`when (ex is not OperationCanceledException)`): "
                + string.Join(", ", violations)
        );
    }

    private static IEnumerable<Type> ProviderNamespaceTypes() =>
        Infrastructure.GetTypes().Where(t => t.Namespace?.StartsWith(ProvidersNamespace) == true);

    private static IEnumerable<Type> ProviderImplementationTypes() =>
        Infrastructure
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(IFantasyProvider).IsAssignableFrom(t));

    private static IEnumerable<Type> DependencyTypes(Type type)
    {
        foreach (var field in type.GetFields(AllDeclared))
        {
            yield return field.FieldType;
        }
        foreach (var property in type.GetProperties(AllDeclared))
        {
            yield return property.PropertyType;
        }
        var invokables = type.GetConstructors(AllDeclared)
            .Cast<MethodBase>()
            .Concat(type.GetMethods(AllDeclared));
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
        || candidate.GetGenericArguments().Any(arg => Mentions(arg, target));

    private static IEnumerable<string> BroadCatchesWithoutCancellationFilter(string path)
    {
        var source = LineCommentRegex().Replace(File.ReadAllText(path), "");
        foreach (Match match in CatchRegex().Matches(source))
        {
            var header = match.Groups["header"].Value;
            var isBroad = !header.Contains('(') || BroadCatchTypeRegex().IsMatch(header);
            if (isBroad && !header.Contains("is not OperationCanceledException"))
            {
                var line = source.AsSpan(0, match.Index).Count('\n') + 1;
                yield return $"{Path.GetFileName(path)}:{line}";
            }
        }
    }

    private static string ProviderSourcePath(string typeName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !File.Exists(Path.Combine(dir.FullName, "FantasyFootballTracker.sln"))
        )
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        var matches = Directory.GetFiles(
            Path.Combine(dir.FullName, "FantasyFootball.Infrastructure", "Providers"),
            typeName + ".cs",
            SearchOption.AllDirectories
        );
        return Assert.Single(matches);
    }

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex LineCommentRegex();

    [GeneratedRegex(@"\bcatch\b(?<header>[^{]*)\{")]
    private static partial Regex CatchRegex();

    // Matches Exception and System.Exception as the caught type, but not narrower types like IOException.
    [GeneratedRegex(@"\(\s*(System\.)?Exception\b")]
    private static partial Regex BroadCatchTypeRegex();
}
