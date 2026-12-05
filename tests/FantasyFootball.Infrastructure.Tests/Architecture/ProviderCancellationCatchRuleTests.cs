using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FantasyFootball.Infrastructure.Tests.Architecture;

/// <summary>
/// Issue #108: a provider catch-all that swallows <see cref="OperationCanceledException"/> turns a
/// caller's abort into fabricated data. Reflection cannot see catch blocks, so this walks the
/// syntax trees of every file under <c>FantasyFootball.Infrastructure/Providers</c>.
/// </summary>
public sealed class ProviderCancellationCatchRuleTests
{
    private static readonly string[] BroadCatchTypeNames =
    [
        "Exception",
        "System.Exception",
        "global::System.Exception",
    ];

    [Fact]
    public void Provider_catch_alls_let_OperationCanceledException_through()
    {
        var files = ProviderSourceFiles();
        Assert.NotEmpty(files);

        var violations = files.SelectMany(file =>
            FindBroadCatchLocationsLettingCancellationBeSwallowed(
                File.ReadAllText(file),
                Path.GetFileName(file)
            )
        );

        Assert.Empty(violations);
    }

    [Theory]
    [InlineData("try { } catch { }")]
    [InlineData("try { } catch (Exception ex) { }")]
    [InlineData("try { } catch (System.Exception ex) { }")]
    [InlineData("try { } catch (global::System.Exception ex) { }")]
    [InlineData("try { } catch (Exception ex) when (ex.Message != \"\") { }")]
    [InlineData("try { } catch (Exception ex) when (ex is OperationCanceledException) { }")]
    [InlineData("try { } catch (OperationCanceledException) { } catch (Exception) { }")]
    [InlineData(
        "try { } catch (OperationCanceledException ex) when (ex.Message == \"\") { throw; } catch (Exception) { }"
    )]
    [InlineData("try { } catch (Exception) { } catch (OperationCanceledException) { throw; }")]
    public void Checker_flags_swallowing_catch_alls(string tryStatement)
    {
        var violations = FindBroadCatchLocationsLettingCancellationBeSwallowed(
            Wrap(tryStatement),
            "Fixture.cs"
        );

        Assert.NotEmpty(violations);
    }

    [Theory]
    [InlineData("try { } catch (Exception ex) when (ex is not OperationCanceledException) { }")]
    [InlineData("try { } catch (Exception ex) when (!(ex is OperationCanceledException)) { }")]
    [InlineData(
        "try { } catch (Exception ex) when (ex is not System.OperationCanceledException) { }"
    )]
    [InlineData("try { } catch (OperationCanceledException) { throw; } catch (Exception) { }")]
    [InlineData("try { } catch (System.IO.IOException) { }")]
    [InlineData("try { } catch (HttpRequestException ex) { }")]
    [InlineData("// catch { }\nvar s = \"catch (Exception) { }\";")]
    public void Checker_accepts_cancellation_safe_catches(string statements)
    {
        var violations = FindBroadCatchLocationsLettingCancellationBeSwallowed(
            Wrap(statements),
            "Fixture.cs"
        );

        Assert.Empty(violations);
    }

    private static string Wrap(string statements) => "class C { void M() { " + statements + "\n} }";

    private static IReadOnlyList<string> FindBroadCatchLocationsLettingCancellationBeSwallowed(
        string source,
        string fileName
    ) =>
        CSharpSyntaxTree
            .ParseText(source)
            .GetRoot()
            .DescendantNodes()
            .OfType<CatchClauseSyntax>()
            .Where(IsBroad)
            .Where(clause =>
                !FilterExcludesCancellation(clause) && !CancellationRethrownFirst(clause)
            )
            .Select(clause =>
                $"{fileName}:{clause.GetLocation().GetLineSpan().StartLinePosition.Line + 1}"
            )
            .ToList();

    private static bool IsBroad(CatchClauseSyntax clause) =>
        clause.Declaration is null
        || BroadCatchTypeNames.Contains(clause.Declaration.Type.ToString());

    private static bool FilterExcludesCancellation(CatchClauseSyntax clause) =>
        clause.Filter is { } filter
        && filter
            .FilterExpression.DescendantNodesAndSelf()
            .Any(node =>
                node switch
                {
                    UnaryPatternSyntax pattern => NamesCancellation(pattern.Pattern),
                    PrefixUnaryExpressionSyntax prefix
                        when prefix.IsKind(SyntaxKind.LogicalNotExpression) => prefix
                        .Operand.DescendantNodesAndSelf()
                        .OfType<BinaryExpressionSyntax>()
                        .Any(binary =>
                            binary.IsKind(SyntaxKind.IsExpression)
                            && NamesCancellation(binary.Right)
                        ),
                    _ => false,
                }
            );

    // An earlier unfiltered `catch (OperationCanceledException)` that rethrows keeps it out of the broad catch.
    private static bool CancellationRethrownFirst(CatchClauseSyntax clause) =>
        clause.Parent is TryStatementSyntax tryStatement
        && tryStatement
            .Catches.TakeWhile(other => other != clause)
            .Any(other =>
                other is { Declaration: { } declaration, Filter: null }
                && NamesCancellation(declaration.Type)
                && other
                    .Block.DescendantNodes()
                    .OfType<ThrowStatementSyntax>()
                    .Any(statement => statement.Expression is null)
            );

    private static bool NamesCancellation(SyntaxNode node) =>
        node.ToString().Trim().Split('.')[^1] == nameof(OperationCanceledException);

    private static List<string> ProviderSourceFiles()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            root is not null
            && !File.Exists(Path.Combine(root.FullName, "FantasyFootballTracker.sln"))
        )
        {
            root = root.Parent;
        }
        Assert.NotNull(root);

        var providers = Path.Combine(root.FullName, "FantasyFootball.Infrastructure", "Providers");
        return Directory.GetFiles(providers, "*.cs", SearchOption.AllDirectories).ToList();
    }
}
