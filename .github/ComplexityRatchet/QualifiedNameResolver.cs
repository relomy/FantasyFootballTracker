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
        var token = root.FindToken(position);

        var memberNames = new List<string>();
        var typeNames = new List<string>();
        string? namespaceName = null;

        for (var current = token.Parent; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case LocalFunctionStatementSyntax lf:
                    memberNames.Insert(0, lf.Identifier.Text);
                    break;
                case MethodDeclarationSyntax m:
                    memberNames.Insert(0, m.Identifier.Text);
                    break;
                case ConstructorDeclarationSyntax c:
                    memberNames.Insert(0, $"{c.Identifier.Text}()");
                    break;
                case DestructorDeclarationSyntax d:
                    memberNames.Insert(0, $"~{d.Identifier.Text}()");
                    break;
                case OperatorDeclarationSyntax op:
                    memberNames.Insert(0, $"operator {op.OperatorToken.Text}");
                    break;
                case ConversionOperatorDeclarationSyntax conv:
                    memberNames.Insert(0, $"operator {conv.Type}");
                    break;
                case IndexerDeclarationSyntax:
                    memberNames.Insert(0, "this[]");
                    break;
                case PropertyDeclarationSyntax p:
                    memberNames.Insert(0, p.Identifier.Text);
                    break;
                case AccessorDeclarationSyntax acc:
                    memberNames.Insert(0, acc.Keyword.Text);
                    break;
                case TypeDeclarationSyntax t:
                    typeNames.Insert(0, t.Identifier.Text);
                    break;
                case BaseNamespaceDeclarationSyntax ns:
                    namespaceName = ns.Name.ToString();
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

    private static string FileToken(string fileName) =>
        Path.GetFileNameWithoutExtension(fileName);
}
