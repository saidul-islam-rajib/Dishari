using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Platform.RuleChecker;

public static class CSharpScanner
{
    private static readonly HashSet<SyntaxKind> _commentKinds =
    [
        SyntaxKind.SingleLineCommentTrivia,
        SyntaxKind.MultiLineCommentTrivia,
        SyntaxKind.SingleLineDocumentationCommentTrivia,
        SyntaxKind.MultiLineDocumentationCommentTrivia,
    ];

    private static readonly HashSet<SyntaxKind> _stringKinds =
    [
        SyntaxKind.StringLiteralToken,
        SyntaxKind.Utf8StringLiteralToken,
        SyntaxKind.SingleLineRawStringLiteralToken,
        SyntaxKind.MultiLineRawStringLiteralToken,
        SyntaxKind.Utf8SingleLineRawStringLiteralToken,
        SyntaxKind.Utf8MultiLineRawStringLiteralToken,
        SyntaxKind.InterpolatedStringTextToken,
        SyntaxKind.CharacterLiteralToken,
    ];

    public static ScannedText Scan(string content)
    {
        var text = SourceText.From(content);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        var comments = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => _commentKinds.Contains(trivia.Kind()))
            .Select(trivia => text.Lines.GetLinePosition(trivia.SpanStart).Line + 1)
            .Distinct()
            .ToArray();

        var characters = content.ToCharArray();

        foreach (var token in root.DescendantTokens().Where(token => _stringKinds.Contains(token.Kind())))
        {
            TextMask.Hide(characters, token.SpanStart, token.Span.End);
        }

        return new ScannedText(comments, new string(characters));
    }
}
