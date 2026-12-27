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

        Assert.Equal("My.App.Outer.TopMethod()", result);
    }

    [Fact]
    public void ResolvesMethodInNestedClass()
    {
        var (line, column) = FindIdentifier(Source, "InnerMethod");

        var result = QualifiedNameResolver.Resolve(Source, "Outer.cs", line, column);

        Assert.Equal("My.App.Outer.Inner.InnerMethod()", result);
    }

    [Fact]
    public void ResolvesLocalFunctionNestedUnderItsEnclosingMethod()
    {
        var (line, column) = FindIdentifier(Source, "LocalHelper", occurrence: 2);

        var result = QualifiedNameResolver.Resolve(Source, "Outer.cs", line, column);

        Assert.Equal("My.App.Outer.MethodWithLocalFunction().LocalHelper()", result);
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
                "My.App.Outer.Inner.InnerMethod()",
                "My.App.Outer.MethodWithLocalFunction()",
                "My.App.Outer.MethodWithLocalFunction().LocalHelper()",
                "My.App.Outer.TopMethod()",
            ],
            declared.Order(StringComparer.Ordinal)
        );
    }

    private const string Overloads = """
        namespace My.App;

        public class Mapper
        {
            public Mapper() { }
            public Mapper(int size) { }
            public string Map(string id) => id;
            public string Map(string id, int count) => id;
            public string Map(ref string id, params int[] rest) => id;
            public string this[int i] => "";
        }
        """;

    [Fact]
    public void OverloadsGetDistinctNamesThatDeclaredNamesShare()
    {
        var (l1, c1) = FindIdentifier(Overloads, "Map(string id)");
        var (l2, c2) = FindIdentifier(Overloads, "Map(string id, int");
        var first = QualifiedNameResolver.Resolve(Overloads, "Mapper.cs", l1, c1);
        var second = QualifiedNameResolver.Resolve(Overloads, "Mapper.cs", l2, c2);

        Assert.Equal("My.App.Mapper.Map(string)", first);
        Assert.Equal("My.App.Mapper.Map(string,int)", second);
        var declared = QualifiedNameResolver.DeclaredNames(Overloads, "Mapper.cs");
        Assert.Contains(first, declared);
        Assert.Contains(second, declared);
        Assert.Contains("My.App.Mapper.Mapper()", declared);
        Assert.Contains("My.App.Mapper.Mapper(int)", declared);
        Assert.Contains("My.App.Mapper.Map(ref string,params int[])", declared);
        Assert.Contains("My.App.Mapper.this[int]", declared);
    }

    [Fact]
    public void OverloadsThatDifferOnlyInGenericArityGetDistinctNames()
    {
        const string source = """
            namespace My.App;

            public class Mapper
            {
                public int Map(int id) => id;
                public int Map<T>(int id) => id;
                public int Map<T, U>(int id) => id;
            }
            """;

        var declared = QualifiedNameResolver.DeclaredNames(source, "Mapper.cs");

        Assert.Equal(
            ["My.App.Mapper.Map(int)", "My.App.Mapper.Map`1(int)", "My.App.Mapper.Map`2(int)"],
            declared.Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void RenamingAParameterKeepsTheName()
    {
        var renamed = Overloads.Replace(
            "string id) =>",
            "string key) =>",
            StringComparison.Ordinal
        );

        Assert.Equal(
            QualifiedNameResolver.DeclaredNames(Overloads, "Mapper.cs"),
            QualifiedNameResolver.DeclaredNames(renamed, "Mapper.cs")
        );
    }

    [Fact]
    public void MembersThatCouldShareAKeyGetDistinctNames()
    {
        const string source = """
            namespace My.App;

            public interface IA { int Get(int id); int this[int i] { get; } }
            public interface IB { int Get(int id); }

            public class Money : IA, IB
            {
                static Money() { }
                public Money() { }
                public static Money operator +(Money a, Money b) => a;
                public static Money operator +(Money a, int b) => a;
                public static implicit operator int(Money m) => 1;
                public static explicit operator int(Money m) => 1;
                int IA.Get(int id) => id;
                int IB.Get(int id) => id;
                int IA.this[int i] => i;
            }
            """;

        var declared = QualifiedNameResolver
            .DeclaredNames(source, "Money.cs")
            .Where(name => name.StartsWith("My.App.Money.", StringComparison.Ordinal))
            .Where(name => !name.EndsWith(".get", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "My.App.Money.IA.Get(int)",
                "My.App.Money.IA.this[int]",
                "My.App.Money.IB.Get(int)",
                "My.App.Money.Money()",
                "My.App.Money.explicit operator int(Money)",
                "My.App.Money.implicit operator int(Money)",
                "My.App.Money.operator +(Money,Money)",
                "My.App.Money.operator +(Money,int)",
                "My.App.Money.static Money()",
            ],
            declared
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
