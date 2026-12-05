namespace ComplexityRatchet.Tests;

public class QualifiedNameResolverTests
{
    private const string Source = """
        namespace My.App;

        public class Outer
        {
            public void TopMethod()
            {
                int x = 1;
            }

            public class Inner
            {
                public void InnerMethod()
                {
                    int y = 2;
                }
            }

            public void MethodWithLocalFunction()
            {
                LocalHelper();

                void LocalHelper()
                {
                    int z = 3;
                }
            }
        }
        """;

    [Fact]
    public void ResolvesTopLevelMethodInNamespacedClass()
    {
        var (line, column) = FindIdentifier(Source, "TopMethod");

        var result = QualifiedNameResolver.Resolve(Source, "Outer.cs", line, column);

        Assert.Equal("My.App.Outer.TopMethod", result);
    }

    [Fact]
    public void ResolvesMethodInNestedClass()
    {
        var (line, column) = FindIdentifier(Source, "InnerMethod");

        var result = QualifiedNameResolver.Resolve(Source, "Outer.cs", line, column);

        Assert.Equal("My.App.Outer.Inner.InnerMethod", result);
    }

    [Fact]
    public void ResolvesLocalFunctionNestedUnderItsEnclosingMethod()
    {
        var (line, column) = FindIdentifier(Source, "LocalHelper", occurrence: 2);

        var result = QualifiedNameResolver.Resolve(Source, "Outer.cs", line, column);

        Assert.Equal("My.App.Outer.MethodWithLocalFunction.LocalHelper", result);
    }

    [Fact]
    public void DistinctMembersWithSameSimpleNameGetDistinctQualifiedNames()
    {
        // Two different methods both containing complexity, distinguished only by their
        // enclosing type — the ratchet must not conflate them.
        var (topLine, topColumn) = FindIdentifier(Source, "TopMethod");
        var (innerLine, innerColumn) = FindIdentifier(Source, "InnerMethod");

        var topName = QualifiedNameResolver.Resolve(Source, "Outer.cs", topLine, topColumn);
        var innerName = QualifiedNameResolver.Resolve(Source, "Outer.cs", innerLine, innerColumn);

        Assert.NotEqual(topName, innerName);
    }

    [Fact]
    public void TopLevelStatementsFallBackToFileScopedSentinel()
    {
        const string topLevelSource = """
            var x = 1;
            if (x > 0)
            {
                x++;
            }
            """;

        var result = QualifiedNameResolver.Resolve(topLevelSource, "Program.cs", 1, 1);

        Assert.Equal("Program.$TopLevelStatements", result);
    }

    [Fact]
    public void DeclaredNamesListEveryMemberUnderTheNameResolveGivesIt()
    {
        // Complexity-1 members draw no S1541 warning; the ratchet still needs to know they exist.
        var declared = QualifiedNameResolver.DeclaredNames(Source, "Outer.cs");

        Assert.Equal(
            [
                "My.App.Outer.Inner.InnerMethod",
                "My.App.Outer.MethodWithLocalFunction",
                "My.App.Outer.MethodWithLocalFunction.LocalHelper",
                "My.App.Outer.TopMethod",
            ],
            declared.Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void DeclaredNamesIncludeTopLevelStatementsSentinel()
    {
        var declared = QualifiedNameResolver.DeclaredNames("var x = 1;", "Program.cs");

        Assert.Equal(["Program.$TopLevelStatements"], declared);
    }

    private static (int Line, int Column) FindIdentifier(
        string source,
        string identifier,
        int occurrence = 1
    )
    {
        var searchFrom = 0;
        var index = -1;
        for (var i = 0; i < occurrence; i++)
        {
            index = source.IndexOf(identifier, searchFrom, StringComparison.Ordinal);
            if (index < 0)
            {
                throw new InvalidOperationException(
                    $"Could not find occurrence {occurrence} of '{identifier}'"
                );
            }

            searchFrom = index + identifier.Length;
        }

        var prefix = source[..index];
        var line = prefix.Count(c => c == '\n') + 1;
        var lastNewline = prefix.LastIndexOf('\n');
        var column = index - lastNewline;

        return (line, column);
    }
}
