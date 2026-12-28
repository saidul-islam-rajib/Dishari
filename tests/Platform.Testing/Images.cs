using System.Reflection;
using System.Text.Json;

namespace Platform.Testing;

public static class Images
{
    private static readonly Dictionary<string, string> _names = Read();

    public static string Database => _names["database"];

    public static string Kafka => _names["kafka"];

    public static string Redis => _names["redis"];

    private static Dictionary<string, string> Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("images.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
