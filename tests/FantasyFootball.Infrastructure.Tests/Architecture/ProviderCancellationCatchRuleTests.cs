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
    [InlineData(
        "try { } catch (Exception ex) when (ex is not OperationCanceledException || Retry()) { }"
    )]
    [InlineData(
        "try { } catch (Exception ex) when (!(ex is OperationCanceledException) || Retry()) { }"
    )]
    [InlineData("try { } catch (Exception ex) when (other is not OperationCanceledException) { }")]
    [InlineData(
        "try { } catch (Exception ex) when (ex is not OperationCanceledException or null) { }"
    )]
    [InlineData("try { } catch (Exception) when (this is not OperationCanceledException) { }")]
    [InlineData(
        "try { } catch (OperationCanceledException) { if (Retry()) { throw; } } catch (Exception) { }"
    )]
    [InlineData(
        "try { } catch (OperationCanceledException) { try { throw; } catch { } } catch (Exception) { }"
    )]
    [InlineData(
        "try { } catch (OperationCanceledException) { throw new Exception(); } catch (Exception) { }"
    )]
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
    [InlineData(
        "try { } catch (OperationCanceledException) { Log(); throw; } catch (Exception) { }"
    )]
    [InlineData(
        "try { } catch (Exception ex) when (ex is not OperationCanceledException && Retry()) { }"
    )]
    [InlineData(
        "try { } catch (Exception ex) when (Retry() && !(ex is OperationCanceledException)) { }"
    )]
    [InlineData(
        "try { } catch (Exception ex) when (Retry() && (ex is not OperationCanceledException && Other())) { }"
    )]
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

    // Only a filter that guarantees exclusion for the catch's own variable counts: the whole filter,
    // or one conjunct of a top-level && chain. An || (or a test on another variable) can still let
    // cancellation into the catch.
    private static bool FilterExcludesCancellation(CatchClauseSyntax clause) =>
        clause.Filter is { } filter
        && clause.Declaration?.Identifier.Text is { Length: > 0 } variable
        && Conjuncts(filter.FilterExpression)
            .Any(conjunct => ExcludesCancellation(conjunct, variable));

    private static IEnumerable<ExpressionSyntax> Conjuncts(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                foreach (var inner in Conjuncts(parenthesized.Expression))
                {
                    yield return inner;
                }
                break;
            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression):
                foreach (var inner in Conjuncts(binary.Left).Concat(Conjuncts(binary.Right)))
                {
                    yield return inner;
                }
                break;
            default:
                yield return expression;
                break;
        }
    }

    private static bool ExcludesCancellation(ExpressionSyntax conjunct, string variable) =>
        conjunct switch
        {
            IsPatternExpressionSyntax
            {
                Expression: IdentifierNameSyntax name,
                Pattern: UnaryPatternSyntax pattern,
            } => name.Identifier.Text == variable && NamesCancellation(pattern.Pattern),
            PrefixUnaryExpressionSyntax prefix
                when prefix.IsKind(SyntaxKind.LogicalNotExpression) => Unparenthesized(
                prefix.Operand
            )
                is BinaryExpressionSyntax { Left: IdentifierNameSyntax name } binary
                && binary.IsKind(SyntaxKind.IsExpression)
                && name.Identifier.Text == variable
                && NamesCancellation(binary.Right),
            _ => false,
        };

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized
            ? Unparenthesized(parenthesized.Expression)
            : expression;

    // An earlier unfiltered OperationCanceledException catch keeps cancellation out of the broad
    // catch only if its block unconditionally rethrows: a bare rethrow at the top level, preceded
    // at most by plain statements (no if / try / loops that could skip it).
    private static bool CancellationRethrownFirst(CatchClauseSyntax clause) =>
        clause.Parent is TryStatementSyntax tryStatement
        && tryStatement
            .Catches.TakeWhile(other => other != clause)
            .Any(other =>
                other is { Declaration: { } declaration, Filter: null }
                && NamesCancellation(declaration.Type)
                && RethrowsUnconditionally(other.Block)
            );

    private static bool RethrowsUnconditionally(BlockSyntax block)
    {
        foreach (var statement in block.Statements)
        {
            if (statement is ThrowStatementSyntax { Expression: null })
            {
                return true;
            }
            if (statement is not (ExpressionStatementSyntax or LocalDeclarationStatementSyntax))
            {
                return false;
            }
        }
        return false;
    }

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
