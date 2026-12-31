namespace Platform.Gateway.Routing;

internal static class OpenPaths
{
    private const char Below = '/';

    public static bool Cover(this IEnumerable<string> paths, PathString asked) => paths.Any(path =>
        path.EndsWith(Below)
            ? asked.StartsWithSegments(path.TrimEnd(Below), out var rest) && rest.HasValue && rest.Value.Trim(Below).Length > 0
            : asked.StartsWithSegments(path));
}
