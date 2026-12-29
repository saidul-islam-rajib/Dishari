using System.Reflection;
using System.Text.Json;

namespace Platform.Testing;

public static class Images
{
    private static readonly Dictionary<string, string> _names = Read();

    public static string Database => _names["database"];

    public static string Kafka => _names["kafka"];

    public static string Redis => _names["redis"];

    public static string Storage => _names["storage"];

    public static byte[] ReadStorageScript()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("storage.sh")!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static Dictionary<string, string> Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("images.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
