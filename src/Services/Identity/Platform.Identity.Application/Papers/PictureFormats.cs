namespace Platform.Identity.Application.Papers;

public static class PictureFormats
{
    private const int NameStart = 8;

    private static readonly (string Name, byte[] Start, byte[] Middle)[] _formats =
    [
        ("image/jpeg", [0xFF, 0xD8, 0xFF], []),
        ("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], []),
        ("image/webp", "RIFF"u8.ToArray(), "WEBP"u8.ToArray()),
    ];

    public static string? Find(ReadOnlySpan<byte> content)
    {
        foreach (var (name, start, middle) in _formats)
        {
            if (content.StartsWith(start)
                && (middle.Length == 0 || (content.Length > NameStart && content[NameStart..].StartsWith(middle))))
            {
                return name;
            }
        }

        return null;
    }
}
