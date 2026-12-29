namespace Platform.RuleChecker;

internal static class TextMask
{
    public static void Hide(char[] characters, int start, int end)
    {
        for (var index = start; index < Math.Min(end, characters.Length); index++)
        {
            if (characters[index] is not ('\n' or '\r'))
            {
                characters[index] = ' ';
            }
        }
    }

    public static int LineAt(string content, int index) => content.AsSpan(0, index).Count('\n') + 1;
}
