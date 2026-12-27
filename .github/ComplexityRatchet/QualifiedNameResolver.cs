using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ComplexityRatchet;

/// <summary>
/// Resolves the qualified name (namespace.Type.Member, with nested types/local functions
/// dotted in) of the symbol enclosing a given source location. Pure syntax-tree analysis —
/// no compilation or semantic model needed, so it works even on a file with unresolved
/// dependencies.
/// </summary>
public static class QualifiedNameResolver
{
    public static string Resolve(string sourceText, string fileName, int line, int column)
    {
        var tree = CSharpSyntaxTree.ParseText(sourceText);
        var root = tree.GetRoot();
        var text = tree.GetText();

        var linePosition = new LinePosition(Math.Max(0, line - 1), Math.Max(0, column - 1));
        if (linePosition.Line >= text.Lines.Count)
        {
            return $"{FileToken(fileName)}.$Unresolved";
        }

        var position = text.Lines.GetPosition(linePosition);
        return NameOf(root.FindToken(position).Parent, fileName);
    }

    /// <summary>
    /// The qualified name of every member declared in the file, measured by S1541 or not, so
    /// the ratchet can tell a member that fell to complexity 1 from one that was removed.
    /// </summary>
    public static IReadOnlySet<string> DeclaredNames(string sourceText, string fileName)
    {
        var root = CSharpSyntaxTree.ParseText(sourceText).GetRoot();
        var names = root.DescendantNodes()
            .Where(node => MemberName(node) is not null)
            .Select(node => NameOf(node, fileName))
            .ToHashSet(StringComparer.Ordinal);
        if (root.ChildNodes().OfType<GlobalStatementSyntax>().Any())
        {
            names.Add($"{FileToken(fileName)}.$TopLevelStatements");
        }

        return names;
    }

    private static string? MemberName(SyntaxNode node) =>
        node switch
        {
            LocalFunctionStatementSyntax lf => lf.Identifier.Text
                + Arity(lf.TypeParameterList)
                + Signature(lf.ParameterList),
            MethodDeclarationSyntax m => Interface(m.ExplicitInterfaceSpecifier)
                + m.Identifier.Text
                + Arity(m.TypeParameterList)
                + Signature(m.ParameterList),
            ConstructorDeclarationSyntax c => (
                c.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : ""
            )
                + c.Identifier.Text
                + Signature(c.ParameterList),
            DestructorDeclarationSyntax d => $"~{d.Identifier.Text}()",
            OperatorDeclarationSyntax op => $"operator {op.OperatorToken.Text}"
                + Signature(op.ParameterList),
            ConversionOperatorDeclarationSyntax conv => $"{conv.ImplicitOrExplicitKeyword.Text} "
                + $"operator {conv.Type}"
                + Signature(conv.ParameterList),
            IndexerDeclarationSyntax ix => Interface(ix.ExplicitInterfaceSpecifier)
                + "this["
                + ParameterTypes(ix.ParameterList.Parameters)
                + "]",
            PropertyDeclarationSyntax p => Interface(p.ExplicitInterfaceSpecifier)
                + p.Identifier.Text,
            AccessorDeclarationSyntax acc => acc.Keyword.Text,
            _ => null,
        };

    // Overloads share an identifier, so the parameter types are part of the name. Parameter
    // names and defaults are left out: renaming a parameter keeps the key, changing a type
    // or the number of parameters makes a new key, which the comparer matches by name to the
    // blocks that left the file and holds to their highest score, not to the new-block limit.
    // Generic overloads such as Map(int) and Map<T>(int) differ only in their type parameters,
    // so the type parameter count joins the name, written like the CLR does: Map`1(int).
    private static string Arity(TypeParameterListSyntax? typeParameters) =>
        typeParameters is null ? "" : $"`{typeParameters.Parameters.Count}";

    // An explicit interface implementation shares its name and parameters with the class's own
    // member or another interface's, so the interface joins the name: IA.Get(int).
    private static string Interface(ExplicitInterfaceSpecifierSyntax? specifier) =>
        specifier is null ? "" : specifier.Name.ToString() + ".";

    private static string Signature(BaseParameterListSyntax list) =>
        "(" + ParameterTypes(list.Parameters) + ")";

    private static string ParameterTypes(SeparatedSyntaxList<ParameterSyntax> parameters) =>
        string.Join(",", parameters.Select(ParameterType));

    private static string ParameterType(ParameterSyntax parameter) =>
        string.Concat(parameter.Modifiers.Where(IsSignatureModifier).Select(m => m.Text + " "))
        + string.Concat((parameter.Type?.ToString() ?? "").Where(ch => !char.IsWhiteSpace(ch)));

    private static bool IsSignatureModifier(SyntaxToken modifier) =>
        modifier.IsKind(SyntaxKind.RefKeyword)
        || modifier.IsKind(SyntaxKind.OutKeyword)
        || modifier.IsKind(SyntaxKind.InKeyword)
        || modifier.IsKind(SyntaxKind.ParamsKeyword);

    private static string NameOf(SyntaxNode? start, string fileName)
    {
        var memberNames = new List<string>();
        var typeNames = new List<string>();
        string? namespaceName = null;

        for (var current = start; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case TypeDeclarationSyntax t:
                    typeNames.Insert(0, t.Identifier.Text);
                    break;
                case BaseNamespaceDeclarationSyntax ns:
                    namespaceName = ns.Name.ToString();
                    break;
                default:
                    if (MemberName(current) is { } member)
                    {
                        memberNames.Insert(0, member);
                    }

                    break;
            }
        }

        if (memberNames.Count == 0 && typeNames.Count == 0)
        {
            // Top-level statements: Sonar reports these against the file itself, not a
            // synthesized Main method (which only exists in the semantic model, not the tree).
            return $"{FileToken(fileName)}.$TopLevelStatements";
        }

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(namespaceName))
        {
            parts.Add(namespaceName);
        }

        parts.AddRange(typeNames);
        parts.AddRange(memberNames);

        return string.Join('.', parts);
    }

    private static string FileToken(string fileName) => Path.GetFileNameWithoutExtension(fileName);
}
