namespace Platform.RuleChecker;

public static class DelimiterScanner
{
    private const string MultilineQuote = "\"\"\"";
    private const string TemplateQuote = "`";
    private const string Shebang = "#!";

    public static ScannedText Scan(string content, LanguageRule language)
    {
        var characters = content.ToCharArray();
        var comments = new List<int>();
        var index = content.StartsWith(Shebang, StringComparison.Ordinal) ? EndOfLine(content, 0) : 0;

        while (index < content.Length)
        {
            if (content[index] == '\\')
            {
                index += 2;
                continue;
            }

            var quote = language.Strings?.FirstOrDefault(candidate => StartsAt(content, index, candidate));

            if (quote is not null && !IsApostrophe(content, index, quote))
            {
                var end = EndOfString(content, index + quote.Length, quote);
                TextMask.Hide(characters, index, end);
                index = end;
                continue;
            }

            var block = language.BlockComments?.FirstOrDefault(candidate => StartsAt(content, index, candidate.Start));

            if (block is not null)
            {
                comments.Add(TextMask.LineAt(content, index));
                var end = content.IndexOf(block.End, index + block.Start.Length, StringComparison.Ordinal);
                index = end < 0 ? content.Length : end + block.End.Length;
                continue;
            }

            if (StartsLineComment(content, index, language))
            {
                comments.Add(TextMask.LineAt(content, index));
                index = EndOfLine(content, index);
                continue;
            }

            index++;
        }

        return new ScannedText(comments, new string(characters));
    }

    private static bool StartsLineComment(string content, int index, LanguageRule language) =>
        language.LineComments?.Any(marker => StartsAt(content, index, marker)) == true
        || (language.SpacedLineComments?.Any(marker => StartsAt(content, index, marker)) == true
            && (index == 0 || char.IsWhiteSpace(content[index - 1])));

    private static bool IsApostrophe(string content, int index, string quote) =>
        quote == "'" && index > 0 && char.IsLetterOrDigit(content[index - 1]);

    private static int EndOfString(string content, int start, string quote)
    {
        var spansLines = quote is MultilineQuote or TemplateQuote;

        for (var index = start; index < content.Length; index++)
        {
            if (content[index] == '\\' && quote != MultilineQuote)
            {
                index++;
            }
            else if (StartsAt(content, index, quote))
            {
                return index + quote.Length;
            }
            else if (content[index] == '\n' && !spansLines)
            {
                return index;
            }
        }

        return content.Length;
    }

    private static int EndOfLine(string content, int index)
    {
        var end = content.IndexOf('\n', index);
        return end < 0 ? content.Length : end;
    }

    private static bool StartsAt(string content, int index, string value) =>
        string.CompareOrdinal(content, index, value, 0, value.Length) == 0;
}
