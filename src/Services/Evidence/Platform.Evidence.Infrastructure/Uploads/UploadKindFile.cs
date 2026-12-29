using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Infrastructure.Uploads;

internal sealed class UploadKindFile : IUploadKinds
{
    private static readonly JsonSerializerOptions _format = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly Dictionary<string, FileKind> _kinds = Read();

    public FileKind? Find(string? contentType) =>
        contentType is not null && _kinds.TryGetValue(contentType, out var kind) ? kind : null;

    private static Dictionary<string, FileKind> Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("upload-kinds.json")!;
        return JsonSerializer.Deserialize<Dictionary<FileKind, string[]>>(stream, _format)!
            .SelectMany(kind => kind.Value.Select(type => (type, kind.Key)))
            .ToDictionary(pair => pair.type, pair => pair.Key, StringComparer.Ordinal);
    }
}
